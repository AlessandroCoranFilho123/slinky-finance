using System.Globalization;
using System.IO;
using SlinkyFinance.Views;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using SlinkyFinance.Data;
using SlinkyFinance.Services;
using SlinkyFinance.Themes;

namespace SlinkyFinance;

public partial class App : Application
{
    public static Servicos? Servicos { get; private set; }

    private const long LimiteLogBytes = 1_000_000;
    private static Mutex? _instanciaUnica;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // SF-052: DatePickerTextBox parseia com a cultura da thread (não com Language);
        // fixa pt-BR para que dd/MM/yyyy funcione em qualquer Windows.
        System.Threading.Thread.CurrentThread.CurrentCulture = Formatacao.CulturaBr;
        System.Threading.Thread.CurrentThread.CurrentUICulture = Formatacao.CulturaBr;

        // F3: uma única instância do aplicativo (evita corrida no SQLite).
        _instanciaUnica = new Mutex(true, @"Local\SlinkyFinance.SingleInstance", out bool primeiraInstancia);
        if (!primeiraInstancia)
        {
            JanelaNativa.TrazerExistenteParaFrente();
            MessageBox.Show(
                "O Slinky Finance já está em execução.",
                "Slinky Finance",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown(1);
            return;
        }

        GC.KeepAlive(_instanciaUnica);

        // Rebrand: traz os dados da marca antiga antes de qualquer log/tema/banco
        // (depois do mutex, para outra instância não migrar ao mesmo tempo).
        Database.MigrarDadosDaMarcaAntiga();

        // WPF usa en-US como cultura padrão de elementos (datas do DatePicker, por exemplo);
        // o aplicativo é pt-BR, então fixa a cultura independentemente do Windows (SF-019).
        FrameworkElement.LanguageProperty.OverrideMetadata(
            typeof(FrameworkElement),
            new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(Formatacao.CulturaBr.IetfLanguageTag)));

        DispatcherUnhandledException += (_, args) =>
        {
            RegistrarLog(args.Exception.ToString());

            MessageBox.Show(
                $"Ocorreu um erro inesperado:\n{args.Exception.Message}",
                "Slinky Finance",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            args.Handled = true;
        };

        try
        {
            InicializarAplicativo();
        }
        catch (Exception ex)
        {
            // SF-009: sem isso, exceção no bootstrap deixa o processo vivo e invisível.
            RegistrarLog(ex.ToString());
            MessageBox.Show(
                $"Falha ao iniciar o Slinky Finance:\n{ex.Message}\n\nBanco de dados: {Database.CaminhoPadrao()}",
                "Slinky Finance",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private void InicializarAplicativo()
    {
        var db = new Database(Database.CaminhoPadrao()) { Log = RegistrarLog };
        db.Initialize();
        if (Environment.GetEnvironmentVariable("SLINKYFINANCE_DB_PATH") is null)
        {
            // Em desenvolvimento/teste (banco isolado) não gera backup do usuário.
            ExecutarBackupDiario(db);
        }

        var transacaoRepo = new TransacaoRepository(db);
        var metaRepo = new MetaRepository(db);
        var carteiraRepo = new CarteiraRepository(db);
        var vinculoRepo = new VinculoMovimentacaoRepository(db);
        var carteiras = new CarteiraService(carteiraRepo, transacaoRepo);
        var transacoes = new TransacaoService(db, transacaoRepo, metaRepo, carteiras, vinculoRepo);

        Servicos = new Servicos(
            db,
            transacoes,
            carteiras,
            new MetaService(metaRepo),
            new CartaoCreditoService(
                db,
                new CartaoCreditoRepository(db),
                new PagamentoCartaoRepository(db),
                transacaoRepo,
                transacoes,
                carteiras),
            new EmprestimoService(db, new EmprestimoRepository(db), transacaoRepo, transacoes),
            new PagamentoPessoalService(db, new PagamentoPessoalRepository(db), transacaoRepo, carteiras));

        TemaManager.Inicializar();

        var janela = new MainWindow();
        MainWindow = janela;
        janela.Show();

        RegistrarLog("startup ok");
    }

    private static void ExecutarBackupDiario(Database db)
    {
        try
        {
            string pasta = Path.Combine(Database.PastaDados, "backups");
            var backup = new BackupService(db.CaminhoBanco, pasta);
            string? criado = backup.ExecutarBackupDiario();
            if (criado is not null)
            {
                RegistrarLog($"backup diário criado: {criado}");
            }
        }
        catch (Exception ex)
        {
            RegistrarLog($"falha no backup diário (não bloqueia inicialização): {ex.Message}");
        }
    }

    internal static void RegistrarLog(string mensagem)
    {
        try
        {
            string pasta = Database.PastaDados;
            string log = Path.Combine(pasta, "erro.log");
            RotacionarSeNecessario(log);
            File.AppendAllText(log, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {mensagem}\n");
        }
        catch
        {
            // diagnóstico best-effort
        }
    }

    /// <summary>Mantém o log de erros pequeno: acima de ~1MB arquiva e conserva 2 gerações.</summary>
    internal static void RotacionarSeNecessario(string caminhoLog)
    {
        var info = new FileInfo(caminhoLog);
        if (!info.Exists || info.Length < LimiteLogBytes)
        {
            return;
        }

        string pasta = info.DirectoryName!;
        string baseNome = Path.GetFileNameWithoutExtension(caminhoLog);
        string arquivado = Path.Combine(pasta, $"{baseNome}-{DateTime.Now:yyyyMMdd-HHmmss}.log");
        File.Move(caminhoLog, arquivado);

        foreach (string antigo in Directory.GetFiles(pasta, $"{baseNome}-*.log")
                     .OrderByDescending(File.GetLastWriteTime)
                     .Skip(2))
        {
            File.Delete(antigo);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Servicos?.Db.Dispose();
        base.OnExit(e);
    }
}
