using Microsoft.Data.Sqlite;
using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Tests;

/// <summary>
/// Cobertura de contratos da migração v0 → v1 que só aparecem com esquemas
/// legados parciais/incompletos, cópia de segurança, logs de reparo, pragmas de
/// conexão, índices, FTS e liberação de arquivos.
/// </summary>
public class MigracaoLegadoTests : IDisposable
{
    private readonly string _dir;
    private const string BancoId = "00000000-0000-0000-0000-000000000001";

    public MigracaoLegadoTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "slinky-mig-legado-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_dir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    private string Caminho(string nome = "legado.db") => Path.Combine(_dir, nome);

    private static void Executar(string caminho, string sql)
    {
        using var conn = new SqliteConnection($"Data Source={caminho};Pooling=false");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static void Executar(Database db, string sql)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = sql;
        cmd.ExecuteNonQuery();
    }

    private static string Escalar(Database db, string sql)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar())!;
    }

    private static string Escalar(string caminho, string sql)
    {
        using var conn = new SqliteConnection($"Data Source={caminho};Pooling=false");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar())!;
    }

    private static string ForeignKeyOnDelete(SqliteConnection conn, string tabela, string colunaFrom)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA foreign_key_list('{tabela}')";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(3), colunaFrom, StringComparison.OrdinalIgnoreCase))
            {
                return reader.GetString(6);
            }
        }

        throw new InvalidOperationException($"FK de {tabela}.{colunaFrom} não encontrada");
    }

    private static string ForeignKeyOnDelete(Database db, string tabela, string colunaFrom) =>
        ForeignKeyOnDelete(db.Connection, tabela, colunaFrom);

    private static void CriarCompraLegadaSemColunasNovas(string caminho)
    {
        Executar(caminho, """
            CREATE TABLE compra_cartao_credito (
                id TEXT PRIMARY KEY,
                nome TEXT NOT NULL,
                valor_total_centavos INTEGER NOT NULL,
                parcelas INTEGER NOT NULL,
                vencimento TEXT NOT NULL
            );
            INSERT INTO compra_cartao_credito (id, nome, valor_total_centavos, parcelas, vencimento)
            VALUES ('cccccccc-0000-0000-0000-000000000001', 'Compra antiga', 60000, 6, '2027-02-10');
            """);
    }

    private static void CriarEmprestimoLegadoSemColunasNovas(string caminho)
    {
        Executar(caminho, """
            CREATE TABLE emprestimo (
                id TEXT PRIMARY KEY,
                tipo TEXT NOT NULL,
                nome TEXT NOT NULL,
                valor_centavos INTEGER NOT NULL,
                data_pagamento TEXT NOT NULL
            );
            INSERT INTO emprestimo (id, tipo, nome, valor_centavos, data_pagamento)
            VALUES ('eeeeeeee-0000-0000-0000-000000000001', 'Emprestei', 'Ana', 15000, '2026-12-01');
            """);
    }

    private static void CriarTresTabelasLegadasComOrfaos(string caminho)
    {
        Executar(caminho, $"""
            CREATE TABLE compra_cartao_credito (
                id TEXT PRIMARY KEY, nome TEXT NOT NULL, valor_total_centavos INTEGER NOT NULL,
                valor_entrada_centavos INTEGER NOT NULL DEFAULT 0, parcelas INTEGER NOT NULL,
                vencimento TEXT NOT NULL, parcelas_pagas INTEGER NOT NULL DEFAULT 0,
                carteira_id TEXT DEFAULT '{BancoId}', transacao_id TEXT
            );
            CREATE TABLE emprestimo (
                id TEXT PRIMARY KEY, tipo TEXT NOT NULL, nome TEXT NOT NULL,
                valor_centavos INTEGER NOT NULL, data_pagamento TEXT NOT NULL,
                carteira_id TEXT DEFAULT '{BancoId}', transacao_id TEXT
            );
            CREATE TABLE cartao_pagamento (
                id TEXT PRIMARY KEY, compra_id TEXT NOT NULL, valor_centavos INTEGER NOT NULL,
                data TEXT NOT NULL, transacao_id TEXT NOT NULL, tipo TEXT NOT NULL
            );
            INSERT INTO compra_cartao_credito
                (id, nome, valor_total_centavos, parcelas, vencimento, parcelas_pagas, carteira_id, transacao_id)
            VALUES ('cccccccc-0000-0000-0000-000000000001', 'Compra', 60000, 6, '2027-02-10', 2, '{BancoId}', NULL);
            INSERT INTO emprestimo (id, tipo, nome, valor_centavos, data_pagamento, transacao_id)
            VALUES ('eeeeeeee-0000-0000-0000-000000000001', 'Emprestei', 'Ana', 15000, '2026-12-01', 'dddddddd-1111-2222-3333-444444444444');
            INSERT INTO cartao_pagamento (id, compra_id, valor_centavos, data, transacao_id, tipo) VALUES
                ('pppppppp-0000-0000-0000-000000000001', 'cccccccc-0000-0000-0000-000000000001', 10000, '2026-11-01', 'dddddddd-5555-6666-7777-888888888888', 'Parcela'),
                ('pppppppp-0000-0000-0000-000000000002', 'cccccccc-0000-0000-0000-000000000001', 10000, '2026-11-02', 'dddddddd-9999-0000-0000-000000000000', 'Entrada');
            """);
    }

    [Fact]
    public void Migracao_LegadoSomenteCompra_CompletaColunasEFk()
    {
        string caminho = Caminho();
        CriarCompraLegadaSemColunasNovas(caminho);

        using var db = new Database(caminho);
        db.Initialize();

        Assert.Contains("SET NULL", ForeignKeyOnDelete(db, "compra_cartao_credito", "transacao_id"));
        Assert.Equal("1", Escalar(db, "PRAGMA user_version"));
        Assert.Equal("0", Escalar(db, "SELECT valor_entrada_centavos FROM compra_cartao_credito"));
        Assert.Equal("0", Escalar(db, "SELECT parcelas_pagas FROM compra_cartao_credito"));
        Assert.Equal(BancoId, Escalar(db, "SELECT carteira_id FROM compra_cartao_credito"));
        Assert.Equal("", Escalar(db, "SELECT COALESCE(transacao_id, '') FROM compra_cartao_credito"));
    }

    [Fact]
    public void Migracao_LegadoSomenteEmprestimo_CompletaColunasEFk()
    {
        string caminho = Caminho();
        CriarEmprestimoLegadoSemColunasNovas(caminho);

        using var db = new Database(caminho);
        db.Initialize();

        Assert.Contains("SET NULL", ForeignKeyOnDelete(db, "emprestimo", "transacao_id"));
        Assert.Equal("1", Escalar(db, "PRAGMA user_version"));
        Assert.Equal("1", Escalar(db, "SELECT gerar_movimentacao FROM emprestimo"));
        Assert.Equal(BancoId, Escalar(db, "SELECT carteira_id FROM emprestimo"));
        Assert.Equal("", Escalar(db, "SELECT COALESCE(transacao_id, '') FROM emprestimo"));
    }

    [Fact]
    public void Migracao_LegadoSomenteCartaoPagamento_CriaFks()
    {
        string caminho = Caminho();
        Executar(caminho, """
            CREATE TABLE cartao_pagamento (
                id TEXT PRIMARY KEY, compra_id TEXT NOT NULL, valor_centavos INTEGER NOT NULL,
                data TEXT NOT NULL, transacao_id TEXT NOT NULL, tipo TEXT NOT NULL
            );
            """);

        using var db = new Database(caminho);
        db.Initialize();

        Assert.Contains("RESTRICT", ForeignKeyOnDelete(db, "cartao_pagamento", "transacao_id"));
        Assert.Contains("CASCADE", ForeignKeyOnDelete(db, "cartao_pagamento", "compra_id"));
        Assert.Equal("1", Escalar(db, "PRAGMA user_version"));
    }

    [Fact]
    public void Migracao_LogaCopiaDeSegurancaEMensagemDeReparoComContagens()
    {
        string caminho = Caminho();
        CriarTresTabelasLegadasComOrfaos(caminho);
        var logs = new List<string>();

        using (var db = new Database(caminho))
        {
            db.Log = logs.Add;
            db.Initialize();
        }

        Assert.Contains(logs, l => l.StartsWith("migração v1: cópia de segurança criada em ", StringComparison.Ordinal));
        string reparo = Assert.Single(logs, l => l.Contains("desvinculados", StringComparison.Ordinal));
        Assert.Equal(
            "migração v1: 0 compra(s) e 1 empréstimo(s) desvinculados de movimentações inexistentes; " +
            "2 pagamento(s) de parcela órfão(s) removido(s) (parcelas_pagas ajustado).",
            reparo);
        Assert.Single(Directory.GetFiles(_dir, "legado.pre-migracao-*.db"));
    }

    [Fact]
    public void Migracao_EmprestimoOrfaoSemOutrosReparos_LogaContagemDoReparo()
    {
        string caminho = Caminho("orfao-emprestimo.db");
        Executar(caminho, """
            CREATE TABLE emprestimo (
                id TEXT PRIMARY KEY, tipo TEXT NOT NULL, nome TEXT NOT NULL,
                valor_centavos INTEGER NOT NULL, data_pagamento TEXT NOT NULL,
                carteira_id TEXT DEFAULT '00000000-0000-0000-0000-000000000001', transacao_id TEXT
            );
            INSERT INTO emprestimo (id, tipo, nome, valor_centavos, data_pagamento, transacao_id)
            VALUES ('eeeeeeee-0000-0000-0000-000000000001', 'Emprestei', 'Ana', 15000, '2026-12-01',
                    'dddddddd-1111-2222-3333-444444444444');
            """);
        var logs = new List<string>();

        using (var db = new Database(caminho))
        {
            db.Log = logs.Add;
            db.Initialize();
        }

        string reparo = Assert.Single(logs, l => l.Contains("desvinculados", StringComparison.Ordinal));
        Assert.Equal(
            "migração v1: 0 compra(s) e 1 empréstimo(s) desvinculados de movimentações inexistentes; " +
            "0 pagamento(s) de parcela órfão(s) removido(s) (parcelas_pagas ajustado).",
            reparo);
        Assert.Equal("", Escalar(caminho, "SELECT COALESCE(transacao_id, '') FROM emprestimo"));
    }

    [Fact]
    public void Migracao_SemOrfaos_CriaBackupSemLogDeReparo()
    {
        string caminho = Caminho("limpo.db");
        Executar(caminho, """
            CREATE TABLE compra_cartao_credito (
                id TEXT PRIMARY KEY, nome TEXT NOT NULL, valor_total_centavos INTEGER NOT NULL,
                parcelas INTEGER NOT NULL, vencimento TEXT NOT NULL
            );
            """);
        var logs = new List<string>();

        using (var db = new Database(caminho))
        {
            db.Log = logs.Add;
            db.Initialize();
        }

        string logBackup = Assert.Single(logs, l => l.StartsWith("migração v1: cópia de segurança criada em ", StringComparison.Ordinal));
        string backup = logBackup["migração v1: cópia de segurança criada em ".Length..];
        Assert.True(File.Exists(backup));
        Assert.Equal("0", Escalar(backup, "PRAGMA user_version"));
        Assert.DoesNotContain(logs, l => l.Contains("desvinculados", StringComparison.Ordinal));
    }

    [Fact]
    public void Migracao_CopiaDeSegurancaComNomeOcupado_AbortaSemAlterarBanco()
    {
        string caminho = Caminho("colisao.db");
        Executar(caminho, """
            CREATE TABLE compra_cartao_credito (
                id TEXT PRIMARY KEY, nome TEXT NOT NULL, valor_total_centavos INTEGER NOT NULL,
                parcelas INTEGER NOT NULL, vencimento TEXT NOT NULL
            );
            """);
        DateTime agora = DateTime.Now;
        for (int i = 0; i < 30; i++)
        {
            string ocupado = Path.Combine(_dir,
                $"colisao.pre-migracao-{agora.AddSeconds(i):yyyyMMdd-HHmmss}.db");
            File.WriteAllText(ocupado, "ocupado");
        }

        using var db = new Database(caminho);
        var ex = Assert.Throws<InvalidOperationException>(() => db.Initialize());

        Assert.Contains("Não foi possível criar a cópia de segurança antes da migração", ex.Message);
        Assert.Equal("0", Escalar(db, "PRAGMA user_version"));
        Assert.Equal("0", Escalar(db,
            "SELECT COUNT(*) FROM pragma_table_info('compra_cartao_credito') WHERE name IN ('valor_entrada_centavos', 'parcelas_pagas', 'carteira_id', 'transacao_id')"));
    }

    [Fact]
    public void Migracao_FkViolada_AbortaComMensagemERollbackPreservaEsquemaLegado()
    {
        string caminho = Caminho("orfa.db");
        Executar(caminho, """
            CREATE TABLE compra_cartao_credito (
                id TEXT PRIMARY KEY, nome TEXT NOT NULL, valor_total_centavos INTEGER NOT NULL,
                valor_entrada_centavos INTEGER NOT NULL DEFAULT 0, parcelas INTEGER NOT NULL,
                vencimento TEXT NOT NULL, parcelas_pagas INTEGER NOT NULL DEFAULT 0,
                carteira_id TEXT, transacao_id TEXT
            );
            INSERT INTO compra_cartao_credito
                (id, nome, valor_total_centavos, parcelas, vencimento, carteira_id, transacao_id)
            VALUES ('cccccccc-0000-0000-0000-000000000001', 'Órfã de carteira', 10000, 1,
                    '2027-01-01', 'ffffffff-ffff-ffff-ffff-ffffffffffff', NULL);
            """);

        using var db = new Database(caminho);
        var ex = Assert.Throws<InvalidOperationException>(() => db.Initialize());

        Assert.Contains("Migração v1 abortada: vínculo órfão em compra_cartao_credito", ex.Message);
        Assert.Equal("0", Escalar(db, "PRAGMA user_version"));
        Assert.Equal("1", Escalar(db, "SELECT COUNT(*) FROM compra_cartao_credito"));
        Assert.Equal("0", Escalar(db, "SELECT COUNT(*) FROM pragma_foreign_key_list('compra_cartao_credito')"));
        Assert.Equal("1", Escalar(db, "PRAGMA foreign_keys"));
    }

    [Fact]
    public void Migracao_BemSucedida_ReligaForeignKeysNaConexao()
    {
        string caminho = Caminho("fk-on.db");
        Executar(caminho, """
            CREATE TABLE compra_cartao_credito (
                id TEXT PRIMARY KEY, nome TEXT NOT NULL, valor_total_centavos INTEGER NOT NULL,
                parcelas INTEGER NOT NULL, vencimento TEXT NOT NULL
            );
            """);

        using var db = new Database(caminho);
        db.Initialize();

        Assert.Equal("1", Escalar(db, "PRAGMA foreign_keys"));
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = """
            INSERT INTO transacao (id, descricao, valor_centavos, tipo, data, carteira_id)
            VALUES ('11111111-1111-1111-1111-111111111111', 'X', 100, 'Entrada', '2026-11-10', 'ffffffff-ffff-ffff-ffff-ffffffffffff')
            """;
        Assert.Throws<SqliteException>(() => cmd.ExecuteNonQuery());
    }

    [Fact]
    public void Initialize_CarteiraNulaEmTransacaoLegada_RecebeCarteiraBanco()
    {
        string caminho = Caminho("transacao-null.db");
        Executar(caminho, """
            CREATE TABLE transacao (
                id TEXT PRIMARY KEY, descricao TEXT NOT NULL, comentario TEXT NOT NULL DEFAULT '',
                valor_centavos INTEGER NOT NULL, tipo TEXT NOT NULL, data TEXT NOT NULL,
                meta_id TEXT, categoria TEXT, carteira_id TEXT
            );
            INSERT INTO transacao (id, descricao, valor_centavos, tipo, data, carteira_id)
            VALUES ('11111111-1111-1111-1111-111111111111', 'Legada', 1000, 'Entrada', '2026-01-01', NULL);
            """);

        using (var db = new Database(caminho))
        {
            db.Initialize();
        }

        Assert.Equal(BancoId,
            Escalar(caminho, "SELECT carteira_id FROM transacao WHERE id = '11111111-1111-1111-1111-111111111111'"));
    }

    [Fact]
    public void Initialize_CriaTodosOsIndicesDeConsulta()
    {
        using var db = new Database(Caminho("indices.db"));
        db.Initialize();

        string[] esperados =
        [
            "idx_transacao_data_desc",
            "idx_transacao_tipo_data",
            "idx_transacao_categoria_data",
            "idx_transacao_meta_id",
            "idx_transacao_carteira_id",
            "idx_meta_nome",
            "idx_carteira_nome",
            "idx_compra_cartao_vencimento",
            "idx_cartao_pagamento_compra",
            "idx_cartao_pagamento_transacao",
            "idx_emprestimo_transacao",
            "idx_compra_cartao_transacao",
            "idx_pagamento_pessoal_vencimento",
            "idx_emprestimo_tipo_data",
            "idx_transferencia_origem",
            "idx_transferencia_destino",
        ];

        var existentes = new HashSet<string>(StringComparer.Ordinal);
        using (var cmd = db.Connection.CreateCommand())
        {
            cmd.CommandText = "SELECT name FROM sqlite_master WHERE type = 'index' AND name LIKE 'idx_%'";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                existentes.Add(reader.GetString(0));
            }
        }

        foreach (string indice in esperados)
        {
            Assert.Contains(indice, existentes);
        }
    }

    [Fact]
    public void Conexao_NaoUsaPoolingEConfiguraPragmas()
    {
        using var db = new Database(Caminho("pragmas.db"));
        db.Initialize();

        var csb = new SqliteConnectionStringBuilder(db.Connection.ConnectionString);
        Assert.False(csb.Pooling);
        Assert.Equal("1", Escalar(db, "PRAGMA foreign_keys"));
        Assert.Equal("5000", Escalar(db, "PRAGMA busy_timeout"));
        Assert.Equal("1", Escalar(db, "PRAGMA synchronous"));
        Assert.Equal("1", Escalar(db, "PRAGMA secure_delete"));
    }

    [Fact]
    public void Dispose_LiberaArquivoDoBanco()
    {
        string caminho = Caminho("liberar.db");
        var db = new Database(caminho);
        db.Initialize();
        Assert.True(File.Exists(caminho));

        db.Dispose();

        Assert.Null(Record.Exception(() => File.Delete(caminho)));
    }

    [Fact]
    public void BancoNovo_NaoCriaCopiaDeSeguranca()
    {
        using var db = new Database(Caminho("novo.db"));
        db.Initialize();

        Assert.Empty(Directory.GetFiles(_dir, "*.pre-migracao-*.db"));
    }

    [Fact]
    public void Repository_TransacaoComComentarioECarteiraNulos_UsaFallbacks()
    {
        string caminho = Caminho("transacao-null-campos.db");
        Executar(caminho, """
            CREATE TABLE transacao (
                id TEXT PRIMARY KEY, descricao TEXT NOT NULL, comentario TEXT,
                valor_centavos INTEGER NOT NULL, tipo TEXT NOT NULL, data TEXT NOT NULL,
                meta_id TEXT, categoria TEXT, carteira_id TEXT
            );
            """);

        using var db = new Database(caminho);
        db.Initialize();
        Executar(db, """
            INSERT INTO transacao (id, descricao, comentario, valor_centavos, tipo, data, carteira_id)
            VALUES ('11111111-2222-3333-4444-555555555555', 'Nula', NULL, 500, 'Entrada', '2026-11-10', NULL)
            """);

        var transacao = new TransacaoRepository(db).BuscarPorId(new Guid("11111111-2222-3333-4444-555555555555"));

        Assert.NotNull(transacao);
        Assert.Equal(string.Empty, transacao!.Comentario);
        Assert.Equal(Database.CarteiraBancoId, transacao.CarteiraId);
    }

    [Fact]
    public void Repository_CompraEEmprestimoComCarteiraNula_UsamCarteiraBanco()
    {
        using var db = new Database(Caminho("planejamento-null.db"));
        db.Initialize();
        Executar(db, """
            INSERT INTO compra_cartao_credito
                (id, nome, valor_total_centavos, parcelas, vencimento, carteira_id)
            VALUES ('aaaaaaaa-0000-0000-0000-000000000001', 'Compra', 10000, 2, '2027-01-10', NULL);
            INSERT INTO emprestimo (id, tipo, nome, valor_centavos, data_pagamento, carteira_id)
            VALUES ('bbbbbbbb-0000-0000-0000-000000000001', 'Emprestei', 'Bia', 5000, '2026-12-10', NULL);
            """);

        var compra = new CartaoCreditoRepository(db).BuscarPorId(new Guid("aaaaaaaa-0000-0000-0000-000000000001"));
        var emprestimo = new EmprestimoRepository(db).BuscarPorId(new Guid("bbbbbbbb-0000-0000-0000-000000000001"));

        Assert.NotNull(compra);
        Assert.Equal(Database.CarteiraBancoId, compra!.CarteiraId);
        Assert.NotNull(emprestimo);
        Assert.Equal(Database.CarteiraBancoId, emprestimo!.CarteiraId);
    }

    [Fact]
    public void Repository_PagamentoPessoalComComentarioNulo_LeComoVazio()
    {
        string caminho = Caminho("pagamento-pessoal-null.db");
        Executar(caminho, """
            CREATE TABLE pagamento_pessoal (
                id TEXT PRIMARY KEY, nome TEXT NOT NULL, valor_centavos INTEGER NOT NULL,
                proximo_vencimento TEXT NOT NULL, ativo INTEGER NOT NULL, comentario TEXT
            );
            """);

        using var db = new Database(caminho);
        db.Initialize();
        Executar(db, """
            INSERT INTO pagamento_pessoal (id, nome, valor_centavos, proximo_vencimento, ativo, comentario)
            VALUES ('cccccccc-0000-0000-0000-000000000001', 'Internet', 9990, '2026-12-05', 1, NULL)
            """);

        var pagamento = new PagamentoPessoalRepository(db)
            .BuscarPorId(new Guid("cccccccc-0000-0000-0000-000000000001"));

        Assert.NotNull(pagamento);
        Assert.Equal(string.Empty, pagamento!.Comentario);
    }

    [Fact]
    public void Fts5_AposExcluirTransacao_IndicePermaneceIntegro()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Compras, 10_00, null,
            "playstation primario", new DateOnly(2026, 11, 10));
        var transacao = app.TransacaoRepo.ListarTodas().Single();

        app.Transacoes.ExcluirTransacao(transacao.Id);

        using var cmd = app.Db.Connection.CreateCommand();
        cmd.CommandText = "INSERT INTO transacao_fts(transacao_fts) VALUES ('integrity-check')";
        Assert.Null(Record.Exception(() => cmd.ExecuteNonQuery()));
    }
}
