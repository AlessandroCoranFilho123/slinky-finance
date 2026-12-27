using Microsoft.Data.Sqlite;
using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Tests;

/// <summary>
/// Integração real com SQLite/FTS5 usando bancos temporários isolados por teste.
/// Garante que o provider nativo carrega em Windows/Linux, que os pragmas de
/// integridade são aplicados e que o índice FTS5 acompanha insert/update/delete.
/// </summary>
public class SqliteFtsIntegrationTests
{
    private static readonly DateOnly Hoje = new(2026, 11, 10);

    [Fact]
    public void BancoIsolado_AtivaPragmasETabelaFts5()
    {
        using var app = new TestApp();

        Assert.True(File.Exists(app.Db.CaminhoBanco));
        Assert.StartsWith(Path.GetTempPath(), app.Db.CaminhoBanco, StringComparison.OrdinalIgnoreCase);

        string journal = Scalar(app.Db, "PRAGMA journal_mode");
        Assert.Equal("wal", journal, ignoreCase: true);

        Assert.Equal("1", Scalar(app.Db, "PRAGMA foreign_keys"));
        Assert.Equal("1", Scalar(app.Db, "PRAGMA user_version"));

        string sqlFts = Scalar(
            app.Db,
            "SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'transacao_fts'");
        Assert.Contains("fts5", sqlFts, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Fts5_AcompanhaInsercaoAtualizacaoEExclusao()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        app.Transacoes.Registrar(
            TipoTransacao.Saida, Categoria.Alimentacao, 50_00, null, "compra no mercado central", Hoje);

        Assert.Single(Buscar(app, "mercado"));
        Assert.Empty(Buscar(app, "padaria"));

        Transacao transacao = app.TransacaoRepo.ListarTodas().Single();
        app.Transacoes.Atualizar(
            transacao.Id, TipoTransacao.Saida, Categoria.Alimentacao, 50_00, null, "jantar na padaria", Hoje);

        Assert.Empty(Buscar(app, "mercado"));
        Assert.Single(Buscar(app, "padaria"));

        app.Transacoes.ExcluirTransacao(transacao.Id);

        Assert.Empty(Buscar(app, "padaria"));
        Assert.Empty(app.TransacaoRepo.ListarTodas());
    }

    private static List<Transacao> Buscar(TestApp app, string termo) =>
        app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro(termo, null, null, null, null));

    private static string Scalar(Database db, string sql)
    {
        using SqliteCommand cmd = db.Connection.CreateCommand();
        cmd.CommandText = sql;
        return Convert.ToString(cmd.ExecuteScalar()) ?? string.Empty;
    }
}
