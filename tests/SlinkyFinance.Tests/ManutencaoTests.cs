using SlinkyFinance.Data;
using SlinkyFinance.Services;

namespace SlinkyFinance.Tests;

public class ManutencaoTests
{
    [Fact]
    public void BackupDiario_CriaArquivoComDados()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 123_00);
        string pasta = NovoDir();

        var backup = new BackupService(app.Db.CaminhoBanco, pasta);
        string? criado = backup.ExecutarBackupDiario();

        Assert.NotNull(criado);
        Assert.True(File.Exists(criado));
        Assert.Contains(DateTime.Today.ToString("yyyy-MM-dd"), criado);

        // o snapshot deve conter os dados
        using var leitura = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={criado};Mode=ReadOnly;Pooling=false");
        leitura.Open();
        using var comando = leitura.CreateCommand();
        comando.CommandText = "SELECT COUNT(*) FROM carteira";
        Assert.Equal(2L, (long)comando.ExecuteScalar()!);
    }

    [Fact]
    public void BackupDiario_SegundaVezNoMesmoDia_EhDispensado()
    {
        using var app = new TestApp();
        string pasta = NovoDir();
        var backup = new BackupService(app.Db.CaminhoBanco, pasta);

        Assert.NotNull(backup.ExecutarBackupDiario());
        Assert.Null(backup.ExecutarBackupDiario());
        Assert.Single(Directory.GetFiles(pasta, "financas-*.db"));
    }

    [Fact]
    public void BackupDiario_PodaAlemDoLimite()
    {
        using var app = new TestApp();
        string pasta = NovoDir();
        // simula 9 backups antigos
        for (int i = 1; i <= 9; i++)
        {
            string antigo = Path.Combine(pasta, $"financas-2026-10-{i:00}.db");
            File.WriteAllText(antigo, "lixo");
            File.SetLastWriteTime(antigo, DateTime.Now.AddDays(-i));
        }

        var backup = new BackupService(app.Db.CaminhoBanco, pasta, manter: 7);
        backup.ExecutarBackupDiario();

        // retenção: os 7 mais recentes no total (incluindo o de hoje)
        Assert.Equal(7, Directory.GetFiles(pasta, "financas-*.db").Length);
    }

    [Fact]
    public void RotacaoDeLog_ArquivaAposUmMegabyte()
    {
        string pasta = NovoDir();
        string log = Path.Combine(pasta, "erro.log");
        File.WriteAllText(log, new string('x', 1_100_000));

        LogArquivo.RotacionarSeNecessario(log);

        Assert.False(File.Exists(log));
        Assert.Single(Directory.GetFiles(pasta, "erro-*.log"));
    }

    [Fact]
    public void RotacaoDeLog_LogPequeno_NaoFazNada()
    {
        string pasta = NovoDir();
        string log = Path.Combine(pasta, "erro.log");
        File.WriteAllText(log, "linha");

        LogArquivo.RotacionarSeNecessario(log);

        Assert.True(File.Exists(log));
        Assert.Empty(Directory.GetFiles(pasta, "erro-*.log"));
    }

    [Fact]
    public void BackupDiario_PastaAninhadaInexistente_CriaPastaEArquivo()
    {
        using var app = new TestApp();
        string pasta = Path.Combine(NovoDir(), "sub", "backups");

        var backup = new BackupService(app.Db.CaminhoBanco, pasta);
        string? criado = backup.ExecutarBackupDiario();

        Assert.NotNull(criado);
        Assert.Equal(pasta, Path.GetDirectoryName(criado));
        Assert.True(File.Exists(criado));
    }

    [Fact]
    public void BackupDiario_DestinoDoDiaJaExiste_RetornaNullEMantemConteudo()
    {
        using var app = new TestApp();
        string pasta = NovoDir();
        string destino = Path.Combine(pasta, $"financas-{DateTime.Today:yyyy-MM-dd}.db");
        File.WriteAllText(destino, "backup anterior");

        var backup = new BackupService(app.Db.CaminhoBanco, pasta);
        string? resultado = backup.ExecutarBackupDiario();

        Assert.Null(resultado);
        Assert.Equal("backup anterior", File.ReadAllText(destino));
        Assert.Single(Directory.GetFiles(pasta, "financas-*.db"));
    }

    [Fact]
    public void RotacaoDeLog_MantemApenasDuasGeracoesArquivadasMaisRecentes()
    {
        string pasta = NovoDir();
        string log = Path.Combine(pasta, "erro.log");
        string antigo1 = Path.Combine(pasta, "erro-20200101-000000.log");
        string antigo2 = Path.Combine(pasta, "erro-20210101-000000.log");
        string antigo3 = Path.Combine(pasta, "erro-20220101-000000.log");
        File.WriteAllText(antigo1, "geracao 1");
        File.WriteAllText(antigo2, "geracao 2");
        File.WriteAllText(antigo3, "geracao 3");
        File.SetLastWriteTime(antigo1, new DateTime(2020, 1, 1));
        File.SetLastWriteTime(antigo2, new DateTime(2021, 1, 1));
        File.SetLastWriteTime(antigo3, new DateTime(2022, 1, 1));
        string conteudoGrande = new string('x', (int)LogArquivo.LimiteBytes);
        File.WriteAllText(log, conteudoGrande);

        LogArquivo.RotacionarSeNecessario(log);

        Assert.False(File.Exists(log));
        string[] arquivados = Directory.GetFiles(pasta, "erro-*.log");
        Assert.Equal(2, arquivados.Length);
        Assert.False(File.Exists(antigo1));
        Assert.False(File.Exists(antigo2));
        Assert.True(File.Exists(antigo3));
        string novoArquivado = arquivados.Single(f => Path.GetFileName(f) != Path.GetFileName(antigo3));
        Assert.Equal(conteudoGrande, File.ReadAllText(novoArquivado));
    }

    [Fact]
    public void RotacaoDeLog_AbaixoDoLimite_NaoRotaciona()
    {
        string pasta = NovoDir();
        string log = Path.Combine(pasta, "erro.log");
        File.WriteAllText(log, new string('x', (int)LogArquivo.LimiteBytes - 1));

        LogArquivo.RotacionarSeNecessario(log);

        Assert.True(File.Exists(log));
        Assert.Empty(Directory.GetFiles(pasta, "erro-*.log"));
    }

    [Fact]
    public void RotacaoDeLog_NoLimiteExato_Rotaciona()
    {
        string pasta = NovoDir();
        string log = Path.Combine(pasta, "erro.log");
        File.WriteAllText(log, new string('x', (int)LogArquivo.LimiteBytes));

        LogArquivo.RotacionarSeNecessario(log);

        Assert.False(File.Exists(log));
        Assert.Single(Directory.GetFiles(pasta, "erro-*.log"));
    }

    [Fact]
    public void BackupDiario_PodaIgnoraArquivosForaDoPadrao()
    {
        using var app = new TestApp();
        string pasta = NovoDir();
        for (int i = 1; i <= 8; i++)
        {
            string antigo = Path.Combine(pasta, $"financas-2026-10-{i:00}.db");
            File.WriteAllText(antigo, "lixo");
            File.SetLastWriteTime(antigo, DateTime.Now.AddDays(-i));
        }

        string outro = Path.Combine(pasta, "notas.txt");
        File.WriteAllText(outro, "manter");
        File.SetLastWriteTime(outro, new DateTime(2020, 1, 1));

        var backup = new BackupService(app.Db.CaminhoBanco, pasta, manter: 7);
        backup.ExecutarBackupDiario();

        Assert.True(File.Exists(outro));
        Assert.Equal(7, Directory.GetFiles(pasta, "financas-*.db").Length);
    }

    [Fact]
    public void RotacaoDeLog_PodaIgnoraArquivosForaDoPadrao()
    {
        string pasta = NovoDir();
        string log = Path.Combine(pasta, "erro.log");
        string antigo1 = Path.Combine(pasta, "erro-20200101-000000.log");
        string antigo2 = Path.Combine(pasta, "erro-20210101-000000.log");
        string antigo3 = Path.Combine(pasta, "erro-20220101-000000.log");
        File.WriteAllText(antigo1, "geracao 1");
        File.WriteAllText(antigo2, "geracao 2");
        File.WriteAllText(antigo3, "geracao 3");
        File.SetLastWriteTime(antigo1, new DateTime(2020, 1, 1));
        File.SetLastWriteTime(antigo2, new DateTime(2021, 1, 1));
        File.SetLastWriteTime(antigo3, new DateTime(2022, 1, 1));

        string outro = Path.Combine(pasta, "notas.txt");
        File.WriteAllText(outro, "manter");
        File.SetLastWriteTime(outro, new DateTime(2019, 1, 1));

        File.WriteAllText(log, new string('x', (int)LogArquivo.LimiteBytes));

        LogArquivo.RotacionarSeNecessario(log);

        Assert.True(File.Exists(outro));
        Assert.Equal(2, Directory.GetFiles(pasta, "erro-*.log").Length);
    }

    [Fact]
    public void BackupDiario_NaoMantemArquivosAbertosAposConcluir()
    {
        string dir = NovoDir();
        string origem = Path.Combine(dir, "origem.db");
        using (var conn = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={origem};Pooling=false"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "CREATE TABLE t (id INTEGER PRIMARY KEY); INSERT INTO t DEFAULT VALUES;";
            cmd.ExecuteNonQuery();
        }
        string pasta = Path.Combine(dir, "backups");

        string? copia = new BackupService(origem, pasta).ExecutarBackupDiario();

        Assert.NotNull(copia);
        Assert.True(File.Exists(copia));
        File.Delete(copia!);
        Assert.False(File.Exists(copia));
        File.Delete(origem);
        Assert.False(File.Exists(origem));
    }

    private static string NovoDir()
    {
        string dir = Path.Combine(Path.GetTempPath(), "slinky-manutencao-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }
}
