using System.IO;
using Microsoft.Data.Sqlite;

namespace SlinkyFinance.Data;

/// <summary>
/// Acesso ao banco SQLite local. Mantém uma conexão de longa duração para a aplicação
/// e inicializa o schema compatível com a versão Java do aplicativo, incluindo as
/// migrations incrementais e o índice de busca textual (FTS5).
/// </summary>
public sealed class Database : IDisposable
{
    /// <summary>Carteiras padrão criadas no primeiro uso (mesmos IDs da versão Java).</summary>
    public static readonly Guid CarteiraBancoId = new("00000000-0000-0000-0000-000000000001");
    public static readonly Guid CarteiraDinheiroFisicoId = new("00000000-0000-0000-0000-000000000002");

    private const string CaminhoPadraoRelativo = "financas.db";

    /// <summary>Versão do schema conhecida por este build (PRAGMA user_version).
    /// v0 = bancos anteriores à migração de FKs (2026-12); v1 = FKs em
    /// compra_cartao_credito/emprestimo/cartao_pagamento (transacao_id) e em
    /// carteira_id + reparo de vínculos órfãos aplicado.</summary>
    private const int VersaoSchemaAtual = 1;

    private readonly SqliteConnectionStringBuilder _builder;
    private SqliteConnection? _connection;
    private int _profundidadeTransacao;

    /// <summary>Sink opcional para mensagens de migração (o App aponta para o erro.log).</summary>
    public Action<string>? Log { get; set; }

    public Database(string caminhoBanco)
    {
        CaminhoBanco = Path.GetFullPath(caminhoBanco);
        Directory.CreateDirectory(Path.GetDirectoryName(CaminhoBanco)!);
        _builder = new SqliteConnectionStringBuilder
        {
            DataSource = CaminhoBanco,
            Mode = SqliteOpenMode.ReadWriteCreate,
            Pooling = false
        };
    }

    public string CaminhoBanco { get; }

    /// <summary>Conexão configurada e aberta sob demanda (pragmas aplicados na abertura).</summary>
    public SqliteConnection Connection
    {
        get
        {
            if (_connection is null)
            {
                _connection = new SqliteConnection(_builder.ToString());
                _connection.Open();
                ConfigurarConexao(_connection);
            }

            return _connection;
        }
    }

    /// <summary>Resolve o caminho do banco de produção na pasta de dados da plataforma.
    /// No Windows, a pasta é %APPDATA%\SlinkyFinance; no Linux, segue XDG_DATA_HOME
    /// ou ~/.local/share. Na primeira execução após o rebrand no Windows, os dados de
    /// %APPDATA%\SmartFinance são copiados para a pasta nova.</summary>
    public static string CaminhoPadrao()
    {
        string? overridePath = Environment.GetEnvironmentVariable("SLINKYFINANCE_DB_PATH");
        if (!string.IsNullOrWhiteSpace(overridePath))
        {
            return overridePath;
        }

        return Path.Combine(PastaDados, CaminhoPadraoRelativo);
    }

    private static string PastaPadrao() => PlatformPaths.DataDirectory;

    /// <summary>Pasta de dados do usuário (banco, backups, tema e log). Fonte única:
    /// nada deve compor %APPDATA% à mão.</summary>
    internal static string PastaDados { get; private set; } = PastaPadrao();

    /// <summary>Pasta de configuração: %APPDATA% no Windows e XDG_CONFIG_HOME/~/.config no Linux.</summary>
    internal static string PastaConfig => PlatformPaths.ConfigDirectory;

    /// <summary>
    /// Chamado no startup do aplicativo: na primeira execução após o rebrand, copia os
    /// dados de %APPDATA%\SmartFinance para a pasta nova (a antiga fica intacta como
    /// salvaguarda). Se a cópia falhar, mantém a pasta antiga para não esconder os dados
    /// do usuário. Nunca roda em testes/desenvolvimento com banco isolado.
    /// </summary>
    internal static void MigrarDadosDaMarcaAntiga()
    {
        if (!OperatingSystem.IsWindows())
        {
            return;
        }

        if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SLINKYFINANCE_DB_PATH"))
            || !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("SLINKYFINANCE_DATA_DIR")))
        {
            return;
        }

        string antiga = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SmartFinance");
        PastaDados = MigrarPastaSeNecessario(antiga, PastaDados);
    }

    /// <summary>
    /// Primeira execução após o rebrand: copia os dados da pasta antiga para a nova
    /// (a antiga fica intacta como salvaguarda) e devolve a pasta a ser usada. Se a
    /// cópia falhar, mantém a pasta antiga para não esconder os dados do usuário.
    /// </summary>
    internal static string MigrarPastaSeNecessario(string antiga, string nova)
    {
        if (Directory.Exists(nova) || !Directory.Exists(antiga))
        {
            return nova;
        }

        string temporaria = nova + ".migrando";
        try
        {
            if (Directory.Exists(temporaria))
            {
                Directory.Delete(temporaria, recursive: true);
            }

            CopiarPasta(antiga, temporaria);
            Directory.Move(temporaria, nova);
            return nova;
        }
        catch
        {
            try
            {
                if (Directory.Exists(temporaria))
                {
                    Directory.Delete(temporaria, recursive: true);
                }
            }
            catch
            {
                // melhor esforço
            }

            return antiga;
        }
    }

    private static void CopiarPasta(string origem, string destino)
    {
        Directory.CreateDirectory(destino);
        foreach (string arquivo in Directory.EnumerateFiles(origem))
        {
            File.Copy(arquivo, Path.Combine(destino, Path.GetFileName(arquivo)));
        }

        foreach (string pasta in Directory.EnumerateDirectories(origem))
        {
            CopiarPasta(pasta, Path.Combine(destino, Path.GetFileName(pasta)));
        }
    }

    private static void ConfigurarConexao(SqliteConnection connection)
    {
        Executar(connection, "PRAGMA foreign_keys = ON");
        Executar(connection, "PRAGMA busy_timeout = 5000");
        Executar(connection, "PRAGMA journal_mode = WAL");
        Executar(connection, "PRAGMA synchronous = NORMAL");
        Executar(connection, "PRAGMA secure_delete = ON");
    }

    private static void Executar(SqliteConnection connection, string sql)
    {
        using var comando = connection.CreateCommand();
        comando.CommandText = sql;
        comando.ExecuteNonQuery();
    }

    /// <summary>
    /// Executa <paramref name="acao"/> dentro de uma transação SQL. Reentrante: chamadas
    /// aninhadas participam da transação externa em vez de criar uma nova.
    /// </summary>
    public void EmTransacao(Action acao)
    {
        if (_profundidadeTransacao > 0)
        {
            acao();
            return;
        }

        using var transacao = Connection.BeginTransaction();
        _profundidadeTransacao++;
        try
        {
            acao();
            transacao.Commit();
        }
        catch
        {
            transacao.Rollback();
            throw;
        }
        finally
        {
            _profundidadeTransacao--;
        }
    }

    public void Initialize()
    {
        MigrarParaVersao1();

        var conn = Connection;

        EmTransacao(() =>
        {
            CriarTabelas(conn);
            MigrarColunasTransacao(conn);
            MigrarColunasPlanejamento(conn);
            CriarIndices(conn);
            CriarBuscaTextual(conn);
            Executar(conn, $"PRAGMA user_version = {VersaoSchemaAtual}");
        });
    }

    /// <summary>
    /// Migração v0 → v1 (2026-12): adiciona FOREIGN KEYs de verdade em
    /// compra_cartao_credito/emprestimo/cartao_pagamento (transacao_id e,
    /// onde faltava, carteira_id). SQLite não altera constraints em tabelas
    /// existentes — é preciso recriar. Estratégia:
    ///   1. cópia de segurança do banco (fora de ambiente de teste);
    ///   2. reparo de órfãos: "transacao_id" pendurado vira NULL (cartão/empréstimo)
    ///      ou o pagamento órfão é removido e parcelas_pagas decrescido (pagamento);
    ///   3. rebuild das três tabelas com as FKs e revalidação global (foreign_key_check).
    /// Tudo dentro de uma transação; em falha, rollback e o banco original fica
    /// utilizável (a cópia de segurança permanece ao lado do banco).
    /// </summary>
    private void MigrarParaVersao1()
    {
        var conn = Connection;

        // Banco novo (nenhuma das tabelas existe): nada a migrar; o schema de
        // criação já nasce com as FKs e o user_version é gravado em Initialize().
        if (!TabelaExiste(conn, "compra_cartao_credito") && !TabelaExiste(conn, "emprestimo") && !TabelaExiste(conn, "cartao_pagamento"))
        {
            return;
        }

        long versao = Convert.ToInt64(Escalar(conn, "PRAGMA user_version"));
        if (versao >= VersaoSchemaAtual)
        {
            return;
        }

        BackupPreMigracao();

        // Garante que as três tabelas existam (bancos legados podem não ter todas)
        // e que as colunas introduzidas nas versões 3.x (carteira_id, transacao_id…)
        // já estejam presentes antes do rebuild. Idempotente.
        CriarTabelas(conn);
        MigrarColunasTransacao(conn);
        MigrarColunasPlanejamento(conn);

        // PRAGMA foreign_keys é no-op dentro de transação: desliga antes, religa depois.
        Executar(conn, "PRAGMA foreign_keys = OFF");
        int reparoCompra = 0, reparoEmprestimo = 0, orfaosPagamento = 0;
        try
        {
            Executar(conn, "BEGIN");

            reparoCompra = ExecutarContando(conn, """
                UPDATE compra_cartao_credito SET transacao_id = NULL
                WHERE transacao_id IS NOT NULL
                  AND transacao_id NOT IN (SELECT id FROM transacao)
                """);

            reparoEmprestimo = ExecutarContando(conn, """
                UPDATE emprestimo SET transacao_id = NULL
                WHERE transacao_id IS NOT NULL
                  AND transacao_id NOT IN (SELECT id FROM transacao)
                """);

            // Pagamentos de parcela cuja movimentação não existe mais (bug histórico
            // de exclusão): remove o registro e devolve a parcela ao contador.
            Executar(conn, """
                UPDATE compra_cartao_credito
                SET parcelas_pagas = MAX(0, parcelas_pagas - (
                    SELECT COUNT(*) FROM cartao_pagamento p
                    WHERE p.compra_id = compra_cartao_credito.id
                      AND p.tipo = 'Parcela'
                      AND NOT EXISTS (SELECT 1 FROM transacao t WHERE t.id = p.transacao_id)))
                WHERE EXISTS (
                    SELECT 1 FROM cartao_pagamento p
                    WHERE p.compra_id = compra_cartao_credito.id
                      AND p.tipo = 'Parcela'
                      AND NOT EXISTS (SELECT 1 FROM transacao t WHERE t.id = p.transacao_id))
                """);

            orfaosPagamento = ExecutarContando(conn, """
                DELETE FROM cartao_pagamento
                WHERE NOT EXISTS (SELECT 1 FROM transacao t WHERE t.id = cartao_pagamento.transacao_id)
                """);

            RecriarTabela(conn, "compra_cartao_credito", """
                CREATE TABLE compra_cartao_credito_new (
                    id                      TEXT PRIMARY KEY,
                    nome                    TEXT    NOT NULL,
                    valor_total_centavos    INTEGER NOT NULL,
                    valor_entrada_centavos  INTEGER NOT NULL DEFAULT 0,
                    parcelas                INTEGER NOT NULL,
                    vencimento              TEXT    NOT NULL,
                    parcelas_pagas          INTEGER NOT NULL DEFAULT 0,
                    carteira_id             TEXT    DEFAULT '00000000-0000-0000-0000-000000000001' REFERENCES carteira (id) ON DELETE SET NULL,
                    transacao_id            TEXT    REFERENCES transacao (id) ON DELETE SET NULL
                )
                """,
                "INSERT INTO compra_cartao_credito_new SELECT id, nome, valor_total_centavos, valor_entrada_centavos, parcelas, vencimento, parcelas_pagas, carteira_id, transacao_id FROM compra_cartao_credito");

            // gerar_movimentacao (D-30) já foi adicionada por MigrarColunasPlanejamento
            // antes do rebuild; o copy a carrega adiante (default 1 nos legados).
            RecriarTabela(conn, "emprestimo", """
                CREATE TABLE emprestimo_new (
                    id             TEXT PRIMARY KEY,
                    tipo           TEXT    NOT NULL,
                    nome           TEXT    NOT NULL,
                    valor_centavos INTEGER NOT NULL,
                    data_pagamento TEXT    NOT NULL,
                    carteira_id    TEXT    DEFAULT '00000000-0000-0000-0000-000000000001' REFERENCES carteira (id) ON DELETE SET NULL,
                    transacao_id   TEXT    REFERENCES transacao (id) ON DELETE SET NULL,
                    gerar_movimentacao INTEGER NOT NULL DEFAULT 1
                )
                """,
                "INSERT INTO emprestimo_new (id, tipo, nome, valor_centavos, data_pagamento, carteira_id, transacao_id, gerar_movimentacao) SELECT id, tipo, nome, valor_centavos, data_pagamento, carteira_id, transacao_id, gerar_movimentacao FROM emprestimo");

            RecriarTabela(conn, "cartao_pagamento", """
                CREATE TABLE cartao_pagamento_new (
                    id             TEXT PRIMARY KEY,
                    compra_id      TEXT    NOT NULL,
                    valor_centavos INTEGER NOT NULL,
                    data           TEXT    NOT NULL,
                    transacao_id   TEXT    NOT NULL REFERENCES transacao (id) ON DELETE RESTRICT,
                    tipo           TEXT    NOT NULL,
                    FOREIGN KEY (compra_id) REFERENCES compra_cartao_credito (id) ON DELETE CASCADE
                )
                """,
                "INSERT INTO cartao_pagamento_new SELECT id, compra_id, valor_centavos, data, transacao_id, tipo FROM cartao_pagamento");

            Executar(conn, "CREATE INDEX IF NOT EXISTS idx_compra_cartao_vencimento ON compra_cartao_credito (vencimento)");
            Executar(conn, "CREATE INDEX IF NOT EXISTS idx_cartao_pagamento_compra ON cartao_pagamento (compra_id)");
            Executar(conn, "CREATE INDEX IF NOT EXISTS idx_emprestimo_tipo_data ON emprestimo (tipo, data_pagamento)");

            // Verifica a integridade ANTES de confirmar: se algo ficou órfão,
            // desfaz tudo (o banco original permanece utilizável).
            using (var check = conn.CreateCommand())
            {
                check.CommandText = "PRAGMA foreign_key_check";
                using var reader = check.ExecuteReader();
                if (reader.Read())
                {
                    throw new InvalidOperationException(
                        $"Migração v1 abortada: vínculo órfão em {reader.GetString(0)} (linha {reader.GetInt64(1)}). Nenhuma alteração foi aplicada.");
                }
            }

            Executar(conn, $"PRAGMA user_version = {VersaoSchemaAtual}");
            Executar(conn, "COMMIT");
        }
        catch
        {
            try { Executar(conn, "ROLLBACK"); } catch { /* já revertido */ }
            Executar(conn, "PRAGMA foreign_keys = ON");
            throw;
        }

        Executar(conn, "PRAGMA foreign_keys = ON");

        if (reparoCompra + reparoEmprestimo + orfaosPagamento > 0)
        {
            Log?.Invoke($"migração v1: {reparoCompra} compra(s) e {reparoEmprestimo} empréstimo(s) desvinculados de movimentações inexistentes; {orfaosPagamento} pagamento(s) de parcela órfão(s) removido(s) (parcelas_pagas ajustado).");
        }
    }

    private void BackupPreMigracao()
    {
        try
        {
            // Sempre que há o que migrar, guarda uma cópia ao lado do banco:
            // migração destrutiva sem rede de segurança não é aceitável.
            if (!File.Exists(CaminhoBanco) || new FileInfo(CaminhoBanco).Length == 0)
            {
                return;
            }

            string backup = Path.Combine(
                Path.GetDirectoryName(CaminhoBanco)!,
                $"{Path.GetFileNameWithoutExtension(CaminhoBanco)}.pre-migracao-{DateTime.Now:yyyyMMdd-HHmmss}.db");
            File.Copy(CaminhoBanco, backup, overwrite: false);
            Log?.Invoke($"migração v1: cópia de segurança criada em {backup}");
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"Não foi possível criar a cópia de segurança antes da migração ({ex.Message}). Migração abortada; o banco está intacto.", ex);
        }
    }

    private static void RecriarTabela(SqliteConnection conn, string tabela, string createSql, string copySql)
    {
        Executar(conn, createSql);
        Executar(conn, copySql);
        Executar(conn, $"DROP TABLE {tabela}");
        Executar(conn, $"ALTER TABLE {tabela}_new RENAME TO {tabela}");
    }

    private static bool TabelaExiste(SqliteConnection conn, string nome) =>
        ObjetoExiste(conn, nome);

    private static long Escalar(SqliteConnection conn, string sql)
    {
        using var comando = conn.CreateCommand();
        comando.CommandText = sql;
        return Convert.ToInt64(comando.ExecuteScalar() ?? 0L);
    }

    private static int ExecutarContando(SqliteConnection conn, string sql)
    {
        using var comando = conn.CreateCommand();
        comando.CommandText = sql;
        return comando.ExecuteNonQuery();
    }

    private static void CriarTabelas(SqliteConnection conn)
    {
        Executar(conn, """
            CREATE TABLE IF NOT EXISTS meta (
                id             TEXT PRIMARY KEY,
                nome           TEXT    NOT NULL,
                alvo_centavos  INTEGER,
                atual_centavos INTEGER NOT NULL DEFAULT 0
            )
            """);

        Executar(conn, """
            CREATE TABLE IF NOT EXISTS carteira (
                id                     TEXT PRIMARY KEY,
                nome                   TEXT    NOT NULL UNIQUE,
                saldo_inicial_centavos INTEGER NOT NULL DEFAULT 0
            )
            """);

        Executar(conn, """
            INSERT OR IGNORE INTO carteira (id, nome, saldo_inicial_centavos)
            VALUES ('00000000-0000-0000-0000-000000000001', 'Banco', 0),
                   ('00000000-0000-0000-0000-000000000002', 'Dinheiro físico', 0)
            """);

        Executar(conn, """
            CREATE TABLE IF NOT EXISTS transacao (
                id             TEXT PRIMARY KEY,
                descricao      TEXT    NOT NULL,
                comentario     TEXT    NOT NULL DEFAULT '',
                valor_centavos INTEGER NOT NULL,
                tipo           TEXT    NOT NULL,
                data           TEXT    NOT NULL,
                meta_id        TEXT,
                categoria      TEXT,
                carteira_id    TEXT    DEFAULT '00000000-0000-0000-0000-000000000001',
                FOREIGN KEY (meta_id) REFERENCES meta (id) ON DELETE SET NULL,
                FOREIGN KEY (carteira_id) REFERENCES carteira (id) ON DELETE SET NULL
            )
            """);

        Executar(conn, """
            CREATE TABLE IF NOT EXISTS compra_cartao_credito (
                id                      TEXT PRIMARY KEY,
                nome                    TEXT    NOT NULL,
                valor_total_centavos    INTEGER NOT NULL,
                valor_entrada_centavos  INTEGER NOT NULL DEFAULT 0,
                parcelas                INTEGER NOT NULL,
                vencimento              TEXT    NOT NULL,
                parcelas_pagas          INTEGER NOT NULL DEFAULT 0,
                carteira_id             TEXT    DEFAULT '00000000-0000-0000-0000-000000000001' REFERENCES carteira (id) ON DELETE SET NULL,
                transacao_id            TEXT    REFERENCES transacao (id) ON DELETE SET NULL
            )
            """);

        Executar(conn, """
            CREATE TABLE IF NOT EXISTS emprestimo (
                id             TEXT PRIMARY KEY,
                tipo           TEXT    NOT NULL,
                nome           TEXT    NOT NULL,
                valor_centavos INTEGER NOT NULL,
                data_pagamento TEXT    NOT NULL,
                carteira_id    TEXT    DEFAULT '00000000-0000-0000-0000-000000000001' REFERENCES carteira (id) ON DELETE SET NULL,
                transacao_id   TEXT    REFERENCES transacao (id) ON DELETE SET NULL,
                gerar_movimentacao INTEGER NOT NULL DEFAULT 1
            )
            """);

        Executar(conn, """
            CREATE TABLE IF NOT EXISTS cartao_pagamento (
                id             TEXT PRIMARY KEY,
                compra_id      TEXT    NOT NULL,
                valor_centavos INTEGER NOT NULL,
                data           TEXT    NOT NULL,
                transacao_id   TEXT    NOT NULL REFERENCES transacao (id) ON DELETE RESTRICT,
                tipo           TEXT    NOT NULL,
                FOREIGN KEY (compra_id) REFERENCES compra_cartao_credito (id) ON DELETE CASCADE
            )
            """);

        // Fase C (D-19): compromissos recorrentes "A pagar" (fora de banco/cartão).
        Executar(conn, """
            CREATE TABLE IF NOT EXISTS pagamento_pessoal (
                id                  TEXT PRIMARY KEY,
                nome                TEXT    NOT NULL,
                valor_centavos      INTEGER NOT NULL,
                proximo_vencimento  TEXT    NOT NULL,
                ativo               INTEGER NOT NULL DEFAULT 1,
                comentario          TEXT    NOT NULL DEFAULT ''
            )
            """);

        Executar(conn, """
            CREATE TABLE IF NOT EXISTS transferencia_carteira (
                id                  TEXT PRIMARY KEY,
                origem_carteira_id  TEXT    NOT NULL,
                destino_carteira_id TEXT    NOT NULL,
                valor_centavos      INTEGER NOT NULL,
                data                TEXT    NOT NULL,
                comentario          TEXT    NOT NULL DEFAULT '',
                FOREIGN KEY (origem_carteira_id) REFERENCES carteira (id) ON DELETE CASCADE,
                FOREIGN KEY (destino_carteira_id) REFERENCES carteira (id) ON DELETE CASCADE
            )
            """);
    }

    /// <summary>Migrations das tabelas de cartão e empréstimo (D-10/D-11/D-30): colunas de
    /// carteira, vínculo com a transação gerada, parcelas pagas e "somente anotação"
    /// (D-30, default 1 = gera movimentação — comportamento D-10 preservado nos
    /// legados). Defaults preservam registros legados (sem movimentação, nada pago).</summary>
    private static void MigrarColunasPlanejamento(SqliteConnection conn)
    {
        AdicionarColunaSeFaltar(conn, "compra_cartao_credito", "valor_entrada_centavos", "INTEGER NOT NULL DEFAULT 0");
        AdicionarColunaSeFaltar(conn, "compra_cartao_credito", "parcelas_pagas", "INTEGER NOT NULL DEFAULT 0");
        AdicionarColunaSeFaltar(conn, "compra_cartao_credito", "carteira_id", "TEXT DEFAULT '00000000-0000-0000-0000-000000000001'");
        AdicionarColunaSeFaltar(conn, "compra_cartao_credito", "transacao_id", "TEXT");
        AdicionarColunaSeFaltar(conn, "emprestimo", "carteira_id", "TEXT DEFAULT '00000000-0000-0000-0000-000000000001'");
        AdicionarColunaSeFaltar(conn, "emprestimo", "transacao_id", "TEXT");
        AdicionarColunaSeFaltar(conn, "emprestimo", "gerar_movimentacao", "INTEGER NOT NULL DEFAULT 1");
    }

    private static void AdicionarColunaSeFaltar(SqliteConnection conn, string tabela, string coluna, string definicao)
    {
        bool existe = false;
        using (var comando = conn.CreateCommand())
        {
            comando.CommandText = $"PRAGMA table_info({tabela})";
            using var reader = comando.ExecuteReader();
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), coluna, StringComparison.OrdinalIgnoreCase))
                {
                    existe = true;
                    break;
                }
            }
        }

        if (!existe)
        {
            Executar(conn, $"ALTER TABLE {tabela} ADD COLUMN {coluna} {definicao}");
        }
    }

    /// <summary>Migrations de bancos criados pela versão Java 2.0 (colunas incrementais).</summary>
    private static void MigrarColunasTransacao(SqliteConnection conn)
    {
        var colunas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var comando = conn.CreateCommand())
        {
            comando.CommandText = "PRAGMA table_info(transacao)";
            using var reader = comando.ExecuteReader();
            while (reader.Read())
            {
                colunas.Add(reader.GetString(1));
            }
        }

        if (colunas.Count == 0)
        {
            return;
        }

        if (!colunas.Contains("comentario"))
        {
            Executar(conn, "ALTER TABLE transacao ADD COLUMN comentario TEXT NOT NULL DEFAULT ''");
        }

        if (!colunas.Contains("categoria"))
        {
            Executar(conn, "ALTER TABLE transacao ADD COLUMN categoria TEXT");
        }

        if (!colunas.Contains("carteira_id"))
        {
            Executar(conn, "ALTER TABLE transacao ADD COLUMN carteira_id TEXT");
        }

        Executar(conn, """
            UPDATE transacao
            SET carteira_id = '00000000-0000-0000-0000-000000000001'
            WHERE carteira_id IS NULL
            """);
    }

    private static void CriarIndices(SqliteConnection conn)
    {
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_transacao_data_desc ON transacao (data DESC)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_transacao_tipo_data ON transacao (tipo, data)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_transacao_categoria_data ON transacao (categoria, data)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_transacao_meta_id ON transacao (meta_id)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_transacao_carteira_id ON transacao (carteira_id)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_meta_nome ON meta (nome COLLATE NOCASE)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_carteira_nome ON carteira (nome COLLATE NOCASE)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_compra_cartao_vencimento ON compra_cartao_credito (vencimento)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_cartao_pagamento_compra ON cartao_pagamento (compra_id)");
        // Guardas de vínculo (VinculoMovimentacaoRepository) e a FK RESTRICT de
        // cartao_pagamento.transacao_id fazem buscas por transacao_id a cada exclusão
        // de transação — sem índice, cada exclusão varre a tabela inteira.
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_cartao_pagamento_transacao ON cartao_pagamento (transacao_id)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_emprestimo_transacao ON emprestimo (transacao_id)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_compra_cartao_transacao ON compra_cartao_credito (transacao_id)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_pagamento_pessoal_vencimento ON pagamento_pessoal (proximo_vencimento)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_emprestimo_tipo_data ON emprestimo (tipo, data_pagamento)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_transferencia_origem ON transferencia_carteira (origem_carteira_id, data)");
        Executar(conn, "CREATE INDEX IF NOT EXISTS idx_transferencia_destino ON transferencia_carteira (destino_carteira_id, data)");
    }

    private static void CriarBuscaTextual(SqliteConnection conn)
    {
        bool indiceCriadoAgora = !ObjetoExiste(conn, "transacao_fts");

        Executar(conn, """
            CREATE VIRTUAL TABLE IF NOT EXISTS transacao_fts USING fts5(
                descricao,
                comentario,
                categoria,
                tipo,
                data,
                content='transacao',
                content_rowid='rowid',
                tokenize='unicode61 remove_diacritics 2'
            )
            """);

        Executar(conn, """
            CREATE TRIGGER IF NOT EXISTS transacao_ai AFTER INSERT ON transacao BEGIN
                INSERT INTO transacao_fts(rowid, descricao, comentario, categoria, tipo, data)
                VALUES (new.rowid, new.descricao, new.comentario, COALESCE(new.categoria, ''), new.tipo, new.data);
            END
            """);

        Executar(conn, """
            CREATE TRIGGER IF NOT EXISTS transacao_ad AFTER DELETE ON transacao BEGIN
                INSERT INTO transacao_fts(transacao_fts, rowid, descricao, comentario, categoria, tipo, data)
                VALUES ('delete', old.rowid, old.descricao, old.comentario, COALESCE(old.categoria, ''), old.tipo, old.data);
            END
            """);

        Executar(conn, """
            CREATE TRIGGER IF NOT EXISTS transacao_au AFTER UPDATE ON transacao BEGIN
                INSERT INTO transacao_fts(transacao_fts, rowid, descricao, comentario, categoria, tipo, data)
                VALUES ('delete', old.rowid, old.descricao, old.comentario, COALESCE(old.categoria, ''), old.tipo, old.data);
                INSERT INTO transacao_fts(rowid, descricao, comentario, categoria, tipo, data)
                VALUES (new.rowid, new.descricao, new.comentario, COALESCE(new.categoria, ''), new.tipo, new.data);
            END
            """);

        if (indiceCriadoAgora)
        {
            Executar(conn, "INSERT INTO transacao_fts(transacao_fts) VALUES ('rebuild')");
        }
    }

    private static bool ObjetoExiste(SqliteConnection conn, string nome)
    {
        using var comando = conn.CreateCommand();
        comando.CommandText = "SELECT 1 FROM sqlite_master WHERE name = $nome LIMIT 1";
        comando.Parameters.AddWithValue("$nome", nome);
        return comando.ExecuteScalar() is not null;
    }

    public void Dispose()
    {
        _connection?.Dispose();
        _connection = null;
    }
}
