using Microsoft.Data.Sqlite;
using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Tests;

/// <summary>
/// Migração v0 → v1 (2026-12): FKs de verdade em compra_cartao_credito,
/// emprestimo e cartao_pagamento, com reparo de vínculos órfãos e cópia de
/// segurança antes de mexer no banco. Um banco legado é montado à mão para
/// provar o caminho completo.
/// </summary>
public class MigrationTests : IDisposable
{
    private readonly string _dir;

    public MigrationTests()
    {
        _dir = Path.Combine(Path.GetTempPath(), "slinky-mig-" + Guid.NewGuid().ToString("N"));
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

    private static string EscalarTexto(string caminho, string sql)
    {
        using var conn = new SqliteConnection($"Data Source={caminho};Pooling=false");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar())!;
    }

    /// <summary>Banco no formato 3.5 (pré-v1): tabelas SEM as novas FKs,
    /// com órfãos reais plantados.</summary>
    private static void CriarBancoLegado(string caminho)
    {
        Executar(caminho, """
            CREATE TABLE carteira (id TEXT PRIMARY KEY, nome TEXT NOT NULL UNIQUE, saldo_inicial_centavos INTEGER NOT NULL DEFAULT 0);
            INSERT INTO carteira (id, nome, saldo_inicial_centavos) VALUES ('00000000-0000-0000-0000-000000000001', 'Banco', 0), ('00000000-0000-0000-0000-000000000002', 'Dinheiro físico', 0);
            CREATE TABLE meta (id TEXT PRIMARY KEY, nome TEXT NOT NULL, alvo_centavos INTEGER, atual_centavos INTEGER NOT NULL DEFAULT 0);
            CREATE TABLE transacao (id TEXT PRIMARY KEY, descricao TEXT NOT NULL, comentario TEXT NOT NULL DEFAULT '', valor_centavos INTEGER NOT NULL, tipo TEXT NOT NULL, data TEXT NOT NULL, meta_id TEXT, categoria TEXT, carteira_id TEXT DEFAULT '00000000-0000-0000-0000-000000000001');
            CREATE TABLE compra_cartao_credito (id TEXT PRIMARY KEY, nome TEXT NOT NULL, valor_total_centavos INTEGER NOT NULL, valor_entrada_centavos INTEGER NOT NULL DEFAULT 0, parcelas INTEGER NOT NULL, vencimento TEXT NOT NULL, parcelas_pagas INTEGER NOT NULL DEFAULT 0, carteira_id TEXT DEFAULT '00000000-0000-0000-0000-000000000001', transacao_id TEXT);
            CREATE TABLE emprestimo (id TEXT PRIMARY KEY, tipo TEXT NOT NULL, nome TEXT NOT NULL, valor_centavos INTEGER NOT NULL, data_pagamento TEXT NOT NULL, carteira_id TEXT DEFAULT '00000000-0000-0000-0000-000000000001', transacao_id TEXT);
            CREATE TABLE cartao_pagamento (id TEXT PRIMARY KEY, compra_id TEXT NOT NULL, valor_centavos INTEGER NOT NULL, data TEXT NOT NULL, transacao_id TEXT NOT NULL, tipo TEXT NOT NULL, FOREIGN KEY (compra_id) REFERENCES compra_cartao_credito (id) ON DELETE CASCADE);
            """);

        // movimentações válidas
        Executar(caminho, """
            INSERT INTO transacao (id, descricao, valor_centavos, tipo, data, categoria, carteira_id) VALUES
              ('aaaaaaaa-0000-0000-0000-000000000001', 'Entrada do acordo', 7500, 'Saida', '2026-11-01', 'Compras', '00000000-0000-0000-0000-000000000001'),
              ('bbbbbbbb-0000-0000-0000-000000000002', 'Salário', 500000, 'Entrada', '2026-11-05', 'Salario', '00000000-0000-0000-0000-000000000001');
            """);

        // compra válida (vínculo ok) + compra com vínculo órfão
        Executar(caminho, """
            INSERT INTO compra_cartao_credito (id, nome, valor_total_centavos, parcelas, vencimento, parcelas_pagas, transacao_id) VALUES
              ('cccccccc-0000-0000-0000-000000000001', 'Válida', 120000, 12, '2027-01-10', 2, 'aaaaaaaa-0000-0000-0000-000000000001'),
              ('cccccccc-0000-0000-0000-000000000002', 'Órfã',   60000, 6,  '2027-02-10', 0, 'dddddddd-1111-2222-3333-444444444444');
            """);

        // empréstimo com vínculo órfão
        Executar(caminho, """
            INSERT INTO emprestimo (id, tipo, nome, valor_centavos, data_pagamento, transacao_id) VALUES
              ('eeeeeeee-0000-0000-0000-000000000001', 'Emprestei', 'Ana', 15000, '2026-12-01', 'dddddddd-5555-6666-7777-888888888888');
            """);

        // pagamentos: 1 válido (tipo Parcela) + 2 órfãos (um Parcela, um Entrada)
        Executar(caminho, """
            INSERT INTO cartao_pagamento (id, compra_id, valor_centavos, data, transacao_id, tipo) VALUES
              ('pppppppp-0000-0000-0000-000000000001', 'cccccccc-0000-0000-0000-000000000001', 10000, '2026-11-10', 'bbbbbbbb-0000-0000-0000-000000000002', 'Parcela'),
              ('pppppppp-0000-0000-0000-000000000002', 'cccccccc-0000-0000-0000-000000000001', 10000, '2026-11-20', 'dddddddd-9999-0000-0000-000000000000', 'Parcela'),
              ('pppppppp-0000-0000-0000-000000000003', 'cccccccc-0000-0000-0000-000000000001', 7500,  '2026-11-02', 'dddddddd-8888-0000-0000-000000000000', 'Entrada');
            """);
    }

    [Fact]
    public void BancoNovo_JaNasceComForeignKeysEVersao1()
    {
        using var app = new TestApp();

        Assert.Equal("1", Scalar(app.Db, "PRAGMA user_version"));
        Assert.Contains("SET NULL", ForeignKeyOnDelete(app.Db, "compra_cartao_credito", "transacao_id"));
        Assert.Contains("SET NULL", ForeignKeyOnDelete(app.Db, "emprestimo", "transacao_id"));
        Assert.Contains("RESTRICT", ForeignKeyOnDelete(app.Db, "cartao_pagamento", "transacao_id"));
        Assert.Contains("SET NULL", ForeignKeyOnDelete(app.Db, "compra_cartao_credito", "carteira_id"));
    }

    [Fact]
    public void Migracao_BancoLegado_ReparaOrfaos_ECriaFKs()
    {
        string caminho = Caminho();
        CriarBancoLegado(caminho);

        using (var db = new Database(caminho))
        {
            db.Initialize();
        }

        // vínculos órfãos neutralizados
        Assert.Equal("", NullIfNull(EscalarTexto(caminho, "SELECT transacao_id FROM compra_cartao_credito WHERE id = 'cccccccc-0000-0000-0000-000000000002'")));
        Assert.Equal("", NullIfNull(EscalarTexto(caminho, "SELECT transacao_id FROM emprestimo WHERE id = 'eeeeeeee-0000-0000-0000-000000000001'")));

        // pagamento órfão do tipo Parcela removido e contador de parcelas decrementado (2 → 1)
        Assert.Equal("1", EscalarTexto(caminho, "SELECT parcelas_pagas FROM compra_cartao_credito WHERE id = 'cccccccc-0000-0000-0000-000000000001'"));
        Assert.Equal("1", EscalarTexto(caminho, "SELECT COUNT(*) FROM cartao_pagamento"));
        Assert.Equal("bbbbbbbb-0000-0000-0000-000000000002",
            EscalarTexto(caminho, "SELECT transacao_id FROM cartao_pagamento"));

        // compra válida preservada intacta
        Assert.Equal("aaaaaaaa-0000-0000-0000-000000000001",
            EscalarTexto(caminho, "SELECT transacao_id FROM compra_cartao_credito WHERE id = 'cccccccc-0000-0000-0000-000000000001'"));

        // D-30: gerar_movimentacao sobrevive ao rebuild com default 1 (legado = D-10)
        Assert.Equal("1", EscalarTexto(caminho,
            "SELECT gerar_movimentacao FROM emprestimo WHERE id = 'eeeeeeee-0000-0000-0000-000000000001'"));

        // FKs presentes após a migração
        using var conn = new SqliteConnection($"Data Source={caminho};Pooling=false");
        conn.Open();
        Assert.Contains("SET NULL", ForeignKeyOnDelete(conn, "compra_cartao_credito", "transacao_id"));
        Assert.Contains("RESTRICT", ForeignKeyOnDelete(conn, "cartao_pagamento", "transacao_id"));
        Assert.Equal("1", Scalar(conn, "PRAGMA user_version"));
    }

    [Fact]
    public void Migracao_CriaCopiaDeSegurancaAntesDeMexer()
    {
        string caminho = Caminho("backup.db");
        CriarBancoLegado(caminho);

        using (var db = new Database(caminho))
        {
            db.Initialize();
        }

        string[] copias = Directory.GetFiles(_dir, "backup.pre-migracao-*.db");
        Assert.Single(copias);
        Assert.True(new FileInfo(copias[0]).Length > 0);
    }

    [Fact]
    public void Migracao_EhIdempotente()
    {
        string caminho = Caminho();
        CriarBancoLegado(caminho);

        using (var db = new Database(caminho)) { db.Initialize(); }
        using (var db = new Database(caminho)) { db.Initialize(); }

        Assert.Equal("1", EscalarTexto(caminho, "PRAGMA user_version"));
        Assert.Equal("1", EscalarTexto(caminho, "SELECT COUNT(*) FROM cartao_pagamento"));
    }

    [Fact]
    public void Migracao_FKImpedeApagarTransacaoVinculadaAPagamento()
    {
        string caminho = Caminho();
        CriarBancoLegado(caminho);

        using (var db = new Database(caminho))
        {
            db.Initialize();
        }

        using var conn = new SqliteConnection($"Data Source={caminho};Pooling=false");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; DELETE FROM transacao WHERE id = 'bbbbbbbb-0000-0000-0000-000000000002'";
        Assert.Throws<SqliteException>(() => cmd.ExecuteNonQuery());
    }

    [Fact]
    public void Migracao_DeleteDeMovimentacaoVinculadaAEmprestimo_AnulaVinculo()
    {
        string caminho = Caminho();
        Executar(caminho, """
            CREATE TABLE carteira (id TEXT PRIMARY KEY, nome TEXT NOT NULL UNIQUE, saldo_inicial_centavos INTEGER NOT NULL DEFAULT 0);
            INSERT INTO carteira (id, nome) VALUES ('00000000-0000-0000-0000-000000000001', 'Banco');
            CREATE TABLE transacao (id TEXT PRIMARY KEY, descricao TEXT NOT NULL, comentario TEXT NOT NULL DEFAULT '', valor_centavos INTEGER NOT NULL, tipo TEXT NOT NULL, data TEXT NOT NULL, meta_id TEXT, categoria TEXT, carteira_id TEXT);
            INSERT INTO transacao (id, descricao, valor_centavos, tipo, data, carteira_id) VALUES
              ('eeeeeeee-1111-2222-3333-444444444444', 'Empréstimo', 10000, 'Entrada', '2026-11-10', '00000000-0000-0000-0000-000000000001');
            CREATE TABLE emprestimo (id TEXT PRIMARY KEY, tipo TEXT NOT NULL, nome TEXT NOT NULL, valor_centavos INTEGER NOT NULL, data_pagamento TEXT NOT NULL, carteira_id TEXT DEFAULT '00000000-0000-0000-0000-000000000001', transacao_id TEXT);
            INSERT INTO emprestimo (id, tipo, nome, valor_centavos, data_pagamento, transacao_id) VALUES
              ('eeeeeeee-9999-0000-0000-000000000001', 'PediEmprestado', 'Carlos', 10000, '2026-12-01', 'eeeeeeee-1111-2222-3333-444444444444');
            """);

        using (var db = new Database(caminho))
        {
            db.Initialize();
        }

        using var conn = new SqliteConnection($"Data Source={caminho};Pooling=false");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA foreign_keys = ON; DELETE FROM transacao WHERE id = 'eeeeeeee-1111-2222-3333-444444444444'";
        cmd.ExecuteNonQuery();

        Assert.Equal("", NullIfNull(EscalarTexto(caminho, "SELECT transacao_id FROM emprestimo WHERE id = 'eeeeeeee-9999-0000-0000-000000000001'")));
    }

    [Fact]
    public void Migracao_BancoV1SemColunaAnotacao_AdicionaComDefault1()
    {
        // Caso do usuário: banco v1 (já migrado em 2026-12) sem a coluna D-30.
        // O Initialize a adiciona com default 1 — empréstimos existentes mantêm
        // o comportamento D-10 (geram movimentação) e o serviço lê o legado.
        string caminho = Caminho("anotacao.db");
        Executar(caminho, """
            CREATE TABLE carteira (id TEXT PRIMARY KEY, nome TEXT NOT NULL UNIQUE, saldo_inicial_centavos INTEGER NOT NULL DEFAULT 0);
            INSERT INTO carteira (id, nome) VALUES ('00000000-0000-0000-0000-000000000001', 'Banco');
            CREATE TABLE transacao (id TEXT PRIMARY KEY, descricao TEXT NOT NULL, comentario TEXT NOT NULL DEFAULT '', valor_centavos INTEGER NOT NULL, tipo TEXT NOT NULL, data TEXT NOT NULL, meta_id TEXT, categoria TEXT, carteira_id TEXT);
            CREATE TABLE emprestimo (id TEXT PRIMARY KEY, tipo TEXT NOT NULL, nome TEXT NOT NULL, valor_centavos INTEGER NOT NULL, data_pagamento TEXT NOT NULL, carteira_id TEXT DEFAULT '00000000-0000-0000-0000-000000000001', transacao_id TEXT);
            INSERT INTO emprestimo (id, tipo, nome, valor_centavos, data_pagamento, transacao_id) VALUES
              ('eeeeeeee-3333-4444-5555-666666666666', 'Emprestei', 'Ana', 15000, '2026-12-01', NULL);
            PRAGMA user_version = 1;
            """);

        using (var db = new Database(caminho))
        {
            db.Initialize();
        }

        Assert.Equal("1", EscalarTexto(caminho,
            "SELECT gerar_movimentacao FROM emprestimo WHERE id = 'eeeeeeee-3333-4444-5555-666666666666'"));

        using var db2 = new Database(caminho);
        db2.Initialize();
        var emprestimo = new EmprestimoRepository(db2)
            .BuscarPorId(Guid.Parse("eeeeeeee-3333-4444-5555-666666666666"));
        Assert.NotNull(emprestimo);
        Assert.True(emprestimo!.GerarMovimentacao);
        Assert.Null(emprestimo.TransacaoId);
    }

    // ── utilitários ───────────────────────────────────────────────────────

    private static string Scalar(Database db, string sql)
    {
        using var cmd = db.Connection.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar())!;
    }

    private static string Scalar(SqliteConnection conn, string sql)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar())!;
    }

    private static string NullIfNull(string valor) => valor ?? string.Empty;

    private static string ForeignKeyOnDelete(SqliteConnection conn, string tabela, string colunaFrom)
    {
        using var cmd = conn.CreateCommand();
        cmd.CommandText = $"PRAGMA foreign_key_list('{tabela}')";
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(reader.GetString(3), colunaFrom, StringComparison.OrdinalIgnoreCase))
            {
                return reader.GetString(6); // on_delete
            }
        }
        throw new InvalidOperationException($"FK de {tabela}.{colunaFrom} não encontrada");
    }

    private static string ForeignKeyOnDelete(Database db, string tabela, string colunaFrom) =>
        ForeignKeyOnDelete(db.Connection, tabela, colunaFrom);
}
