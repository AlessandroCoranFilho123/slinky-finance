using System.Diagnostics;
using System.IO;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Conditions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using Microsoft.Data.Sqlite;
using Xunit;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Testes de interface com automação real (UIA/FlaUI). Lançam o aplicativo
/// com banco isolado em %TEMP% e exercitam navegação, diálogos, teclado,
/// persistência e tema. Executam em uma sessão interativa do Windows
/// (no CI rodam no runner windows-latest, exceto os dois testes sensíveis a
/// ambiente — ver ci.yml).
/// </summary>
[Trait("Category", "GUI")]
public class GuiTests : IClassFixture<GuiTests.AppFixture>, IDisposable
{
    private readonly AppFixture _fx;

    public GuiTests(AppFixture fx) => _fx = fx;

    public class AppFixture : IDisposable
    {
        public AppFixture()
        {
            DiretorioTemp = Path.Combine(Path.GetTempPath(), "slinky-guitests-" + Guid.NewGuid().ToString("N"));
            string pastaDados = Path.Combine(DiretorioTemp, "data");
            string pastaConfig = Path.Combine(DiretorioTemp, "config");
            Directory.CreateDirectory(DiretorioTemp);
            Directory.CreateDirectory(pastaDados);
            Directory.CreateDirectory(pastaConfig);
            CaminhoBanco = Path.Combine(DiretorioTemp, "gui.db");
            CaminhoConfig = Path.Combine(pastaConfig, "settings.json");

            string exe = Path.Combine(AppContext.BaseDirectory, "SlinkyFinance.exe");
            Assert.True(File.Exists(exe), $"exe não encontrado: {exe}");

            var psi = new ProcessStartInfo
            {
                FileName = exe,
                UseShellExecute = false
            };
            psi.EnvironmentVariables["SLINKYFINANCE_DB_PATH"] = CaminhoBanco;
            psi.EnvironmentVariables["SLINKYFINANCE_DATA_DIR"] = pastaDados;
            psi.EnvironmentVariables["SLINKYFINANCE_CONFIG_DIR"] = pastaConfig;

            Processo = Process.Start(psi)!;
            Automation = new UIA3Automation();

            // Não usar GetMainWindow: o host .NET cria uma janela oculta com o nome do
            // exe, que pode ser retornada antes da janela real (falhou no CI). Espera
            // por uma janela de topo com o título do aplicativo; leitura de título é
            // defensiva porque a janela oculta do host não suporta a propriedade Name.
            Janela = Retry.WhileNull(
                    () => Application.Attach(Processo)
                        .GetAllTopLevelWindows(Automation)
                        .FirstOrDefault(w => string.Equals(
                            w.Properties.Name.ValueOrDefault, "Slinky Finance", StringComparison.Ordinal)),
                    TimeSpan.FromSeconds(40),
                    ignoreException: true).Result
                ?? throw new InvalidOperationException("janela principal não apareceu");
            Janela.WaitUntilClickable(TimeSpan.FromSeconds(10));
        }

        public Process Processo { get; }
        public UIA3Automation Automation { get; }
        public FlaUI.Core.AutomationElements.Window Janela { get; }
        public string DiretorioTemp { get; }
        public string CaminhoBanco { get; }
        public string CaminhoConfig { get; }

        public FlaUI.Core.AutomationElements.Window? DialogoAtivo()
        {
            return Retry.WhileNull(() => Janela.ModalWindows.FirstOrDefault(),
                    TimeSpan.FromSeconds(5), ignoreException: true).Result;
        }

        /// <summary>Diálogo aberto agora, sem espera (para loops de fechamento).</summary>
        public FlaUI.Core.AutomationElements.Window? DialogoAberto()
        {
            return Janela.ModalWindows.FirstOrDefault();
        }

        /// <summary>Aguarda o fechamento do diálogo modal aberto, sem sleep fixo.</summary>
        public bool AguardarFecharDialogo(TimeSpan? limite = null)
        {
            Retry.WhileNull(
                () => Janela.ModalWindows.Length == 0 ? (bool?)true : null,
                limite ?? TimeSpan.FromSeconds(5),
                ignoreException: true);
            return Janela.ModalWindows.Length == 0;
        }

        public int ContarTransacoes()
        {
            using var conn = new SqliteConnection($"Data Source={CaminhoBanco};Mode=ReadOnly;Pooling=false");
            conn.Open();
            using var comando = conn.CreateCommand();
            comando.CommandText = "SELECT COUNT(*) FROM transacao";
            return (int)(long)comando.ExecuteScalar()!;
        }

        public void Dispose()
        {
            try
            {
                if (!Processo.HasExited)
                {
                    Processo.Kill(entireProcessTree: true);
                    // aguarda o handle/mutex de instância única ser liberado antes
                    // do próximo teste lançar outro processo do app
                    Processo.WaitForExit(5000);
                }
            }
            catch
            {
                // encerramento best-effort
            }

            Automation.Dispose();
            Processo.Dispose();

            try
            {
                Directory.Delete(DiretorioTemp, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }

    private FlaUI.Core.AutomationElements.AutomationElement? Buscar(string automationId, int segundos = 10)
    {
        return Retry.WhileNull(
                () => _fx.Janela.FindFirstDescendant(cf => cf.ByAutomationId(automationId)),
                TimeSpan.FromSeconds(segundos)).Result;
    }

    private FlaUI.Core.AutomationElements.AutomationElement? BuscarPorNome(string nome, int segundos = 10)
    {
        return Retry.WhileNull(
                () => _fx.Janela.FindFirstDescendant(cf => cf.ByName(nome)),
                TimeSpan.FromSeconds(segundos)).Result;
    }

    private FlaUI.Core.AutomationElements.Window AbrirDialogo(string botao)
    {
        BuscarPorNome(botao)!.AsButton().Invoke();
        var dialogo = _fx.DialogoAtivo()
            ?? throw new InvalidOperationException($"diálogo não abriu ao clicar em '{botao}'");
        return dialogo;
    }

    /// <summary>Busca elemento no diálogo com retry: o conteúdo pode ainda estar
    /// sendo materializado na árvore UIA no instante em que a janela aparece.</summary>
    private FlaUI.Core.AutomationElements.AutomationElement NoDialogo(
        FlaUI.Core.AutomationElements.Window dialogo, string automationId)
    {
        return Retry.WhileNull(
                () => dialogo.FindFirstDescendant(cf => cf.ByAutomationId(automationId)),
                TimeSpan.FromSeconds(10),
                ignoreException: true).Result
            ?? throw new InvalidOperationException($"'{automationId}' não encontrado no diálogo");
    }

    [Fact]
    public void JanelaPrincipal_Abre_ComDashboard()
    {
        // a fixture é compartilhada pela classe: navegue ao início para não
        // depender de outros testes terem deixado a tela inicial ativa
        ClicarNav("NavInicio");
        Assert.Equal("Slinky Finance", _fx.Janela.Title);
        Assert.NotNull(BuscarPorNome("Saldo disponível"));
        Assert.NotNull(BuscarPorNome("Transações recentes"));
        Assert.NotNull(BuscarPorNome("Metas"));
    }

    [Fact]
    public void Navegacao_AlcancarTodasAsVisoes()
    {
        (string navId, string marcador)[] visoes =
        {
            ("NavTransacoes", "Todas as transações"),
            ("NavMetas", "Metas"),
            ("NavCartoes", "Cartão de crédito"),
            ("NavEmprestimos", "Emprestei pra alguém"),
        };

        foreach (var (navId, marcador) in visoes)
        {
            ClicarNav(navId);
            Assert.True(BuscarPorNome(marcador, 10) is not null,
                $"marcador '{marcador}' não apareceu após clicar {navId}");
        }

        ClicarNav("NavInicio");
        Assert.NotNull(BuscarPorNome("Saldo disponível"));
    }

    /// <summary>Ativa um item da navegação sem injetar entrada do SO (ver <see cref="UiA.Invocar"/>).</summary>
    private void ClicarNav(string navId)
    {
        var botao = Buscar(navId) ?? throw new InvalidOperationException($"{navId} não encontrado");
        UiA.Invocar(botao);
    }

    [Fact]
    public void NovaTransacao_ViaUi_PersisteNoBanco()
    {
        ClicarNav("NavTransacoes");
        int antes = _fx.ContarTransacoes();

        var dialogo = AbrirDialogo("+ Nova transação");

        NoDialogo(dialogo, "CampoValor").AsTextBox().Text = "42,50";
        NoDialogo(dialogo, "CampoComentario").AsTextBox().Text = "compra gui teste";

        var categoria = NoDialogo(dialogo, "ComboCategoria").AsComboBox();
        categoria.Expand();
        categoria.Select(0); // Salário

        NoDialogo(dialogo, "BotaoSalvar").AsButton().Invoke();

        Assert.True(_fx.AguardarFecharDialogo(), "diálogo não fechou ao salvar");

        Assert.Equal(antes + 1, _fx.ContarTransacoes());

        using var conn = new SqliteConnection($"Data Source={_fx.CaminhoBanco};Mode=ReadOnly;Pooling=false");
        conn.Open();
        using var comando = conn.CreateCommand();
        comando.CommandText = "SELECT COUNT(*) FROM transacao WHERE comentario = 'compra gui teste' AND valor_centavos = 4250";
        Assert.Equal(1L, (long)comando.ExecuteScalar()!);
    }

    [Fact]
    public void Dialogo_FechaComEscape()
    {
        var dialogo = AbrirDialogo("+ Nova transação");
        dialogo.Focus();
        Foco.Exigir(_fx.Processo, "ESC no diálogo");

        // ESC é idempotente (fechar de novo não faz nada); reforçar cobre sessões
        // em que a primeira tecla se perde com a janela disputando o foco
        for (int i = 0; i < 3 && _fx.DialogoAberto() is not null; i++)
        {
            Keyboard.Press(VirtualKeyShort.ESC);
            Keyboard.Release(VirtualKeyShort.ESC);
            _fx.AguardarFecharDialogo(TimeSpan.FromMilliseconds(400));
        }

        Assert.True(_fx.AguardarFecharDialogo(TimeSpan.FromSeconds(1)), "diálogo não fechou com ESC");
    }

    [Fact]
    public void CarteirasDialog_AbreEFechaComEscape()
    {
        ClicarNav("NavInicio");
        var dialogo = AbrirDialogo("Carteiras");

        NoDialogo(dialogo, "CampoBanco").Focus();
        Foco.Exigir(_fx.Processo, "ESC no diálogo");

        // ESC é idempotente (fechar de novo não faz nada); reforçar cobre sessões
        // em que a primeira tecla se perde com a janela disputando o foco
        for (int i = 0; i < 3 && _fx.DialogoAberto() is not null; i++)
        {
            Keyboard.Press(VirtualKeyShort.ESC);
            Keyboard.Release(VirtualKeyShort.ESC);
            _fx.AguardarFecharDialogo(TimeSpan.FromMilliseconds(400));
        }

        Assert.True(_fx.AguardarFecharDialogo(TimeSpan.FromSeconds(1)), "diálogo não fechou com ESC");
    }

    [Fact]
    public void AlternarTema_AlteraPersistenciaEVolta()
    {
        string original = File.Exists(_fx.CaminhoConfig) ? File.ReadAllText(_fx.CaminhoConfig) : "";

        try
        {
            var botaoTema = Buscar("BotaoTema")!.AsButton();

            botaoTema.Invoke();
            string depoisPrimeiro = LerTema();
            Assert.NotEqual("sistema", depoisPrimeiro);

            botaoTema.Invoke();
            string depoisSegundo = LerTema();
            Assert.NotEqual(depoisPrimeiro, depoisSegundo);
        }
        finally
        {
            if (File.Exists(_fx.CaminhoConfig))
            {
                File.WriteAllText(_fx.CaminhoConfig, original);
            }
        }
    }

    private string LerTema()
    {
        return File.Exists(_fx.CaminhoConfig)
            ? File.ReadAllText(_fx.CaminhoConfig)
            : "";
    }

    public void Dispose()
    {
        // a fixture cuida do encerramento; garantia extra: fechar diálogos abertos
        try
        {
            _fx.DialogoAtivo()?.Close();
        }
        catch
        {
        }
    }
}
