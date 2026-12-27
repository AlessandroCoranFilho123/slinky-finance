using System.Globalization;
using System.IO;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using SlinkyFinance.Data;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class App : Application
{
    private const long LimiteLogBytes = 1_000_000;

    private Database? _banco;
    private InstanciaUnica? _instancia;
    private Window? _janelaPrincipal;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // O aplicativo é pt-BR: fixa a cultura independentemente do SO (datas dd/MM/yyyy,
            // moeda R$), como o App WPF faz (SF-019).
            Thread.CurrentThread.CurrentCulture = Formatacao.CulturaBr;
            Thread.CurrentThread.CurrentUICulture = Formatacao.CulturaBr;

            // Brushes das ThemeDictionaries a partir da paleta do Core (fonte única de verdade).
            MontarTemas();

            // Instância única multiplataforma (lock + IPC). Se já há uma instância, ela foi
            // avisada para se ativars e este processo encerra (evita corrida no SQLite).
            _instancia = InstanciaUnica.TentarCriar();
            if (_instancia is null)
            {
                desktop.Shutdown();
                return;
            }

            try
            {
                InicializarAplicativo(desktop);
            }
            catch (Exception ex)
            {
                // SF-009: sem isto, exceção no bootstrap deixaria o processo vivo e invisível.
                _ = MostrarErroEEncerrarAsync(ex, desktop);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private void InicializarAplicativo(IClassicDesktopStyleApplicationLifetime desktop)
    {
        // Rebrand: traz os dados da marca antiga antes de qualquer log/tema/banco (Windows).
        Database.MigrarDadosDaMarcaAntiga();

        _banco = new Database(Database.CaminhoPadrao());
        _banco.Initialize();

        if (Environment.GetEnvironmentVariable("SLINKYFINANCE_DB_PATH") is null)
        {
            // Em desenvolvimento/teste (banco isolado) não gera backup do usuário.
            ExecutarBackupDiario(_banco);
        }

        var servicos = ServicosFactory.Criar(_banco);

        TemaManager.Inicializar();

        // Segunda instância connectou no pipe: traz a janela principal para frente.
        _instancia!.Ativada += () => Dispatcher.UIThread.Post(() =>
        {
            if (_janelaPrincipal is { } janela)
            {
                janela.WindowState = WindowState.Normal;
                janela.Activate();
            }
        });

        var janela = new MainWindow(servicos);
        _janelaPrincipal = janela;
        desktop.MainWindow = janela;
        janela.Show();

        desktop.Exit += (_, _) =>
        {
            _banco?.Dispose();
            _instancia?.Dispose();
        };

        RegistrarLog("startup ok");
    }

    private async Task MostrarErroEEncerrarAsync(Exception ex, IClassicDesktopStyleApplicationLifetime desktop)
    {
        RegistrarLog(ex.ToString());

        try
        {
            await Dialogos.DialogoMensagem.MostrarAsync(
                null,
                $"Falha ao iniciar o Slinky Finance:\n{ex.Message}\n\nBanco de dados: {Database.CaminhoPadrao()}",
                "Slinky Finance");
        }
        catch
        {
            // melhor esforço: se nem o diálogo abrir, encerra mesmo assim
        }

        desktop.Shutdown(1);
    }

    /// <summary>Monta as ThemeDictionaries Light/Dark a partir de <see cref="Paleta"/>.</summary>
    private void MontarTemas()
    {
        static ResourceDictionary Montar(IReadOnlyDictionary<string, string> cores)
        {
            var dicionario = new ResourceDictionary();
            foreach (var (chave, hex) in cores)
            {
                dicionario[chave] = new SolidColorBrush(Color.Parse(hex));
            }

            return dicionario;
        }

        Resources.ThemeDictionaries[ThemeVariant.Light] = Montar(Paleta.Clara);
        Resources.ThemeDictionaries[ThemeVariant.Dark] = Montar(Paleta.Escura);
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
}
