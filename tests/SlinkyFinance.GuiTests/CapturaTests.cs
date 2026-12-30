using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.UIA3;
using Microsoft.Data.Sqlite;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using Xunit;
using Xunit.Abstractions;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Captura TODAS as telas e diálogos nos temas claro e escuro, com banco
/// populado cobrindo os estados visuais (metas em três faixas de progresso,
/// compras vencida/próxima/distante, empréstimos nos dois tipos) — base para
/// verificação de cores, contraste e uniformidade dos cartões.
/// </summary>
[Trait("Category", "Captura")]
public class CapturaTests : IDisposable
{
    private readonly ITestOutputHelper _saida;
    private readonly string _dirTemp;
    private readonly string _caminhoBanco;
    private readonly string _pastaCapturas;
    private readonly string _caminhoConfig;
    private readonly Process _processo;
    private readonly UIA3Automation _automation;
    private readonly Window _janela;
    private readonly HashSet<string> _capturasVistas = new();

    public CapturaTests(ITestOutputHelper saida)
    {
        _saida = saida;
        _dirTemp = Path.Combine(Path.GetTempPath(), "slinky-captura-" + Guid.NewGuid().ToString("N"));
        string pastaDados = Path.Combine(_dirTemp, "data");
        string pastaConfig = Path.Combine(_dirTemp, "config");
        Directory.CreateDirectory(pastaDados);
        Directory.CreateDirectory(pastaConfig);
        _caminhoBanco = Path.Combine(_dirTemp, "captura.db");
        // Capturas vão para %TEMP% por padrão (não sujam o repositório). Para gerar as
        // imagens de docs/imagens, defina SLINKYFINANCE_CAPTURAS_DIR com o caminho alvo.
        _pastaCapturas = Environment.GetEnvironmentVariable("SLINKYFINANCE_CAPTURAS_DIR")
            ?? Path.Combine(Path.GetTempPath(), "slinkyfinance-capturas");
        Directory.CreateDirectory(_pastaCapturas);
        _caminhoConfig = Path.Combine(pastaConfig, "settings.json");

        PopularBancoDeExemplo(_caminhoBanco);

        var psi = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "SlinkyFinance.exe"),
            UseShellExecute = false
        };
        psi.EnvironmentVariables["SLINKYFINANCE_DB_PATH"] = _caminhoBanco;
        psi.EnvironmentVariables["SLINKYFINANCE_DATA_DIR"] = pastaDados;
        psi.EnvironmentVariables["SLINKYFINANCE_CONFIG_DIR"] = pastaConfig;
        _processo = Process.Start(psi)!;
        _automation = new UIA3Automation();

        _janela = Retry.WhileNull(() => Application.Attach(_processo)
                .GetAllTopLevelWindows(_automation)
                .FirstOrDefault(w => w.Properties.Name.ValueOrDefault == "Slinky Finance"),
            TimeSpan.FromSeconds(30), ignoreException: true).Result
            ?? throw new InvalidOperationException("janela principal não apareceu");
        _janela.WaitUntilClickable(TimeSpan.FromSeconds(10));
        _janela.SetForeground();
    }

    [Fact]
    public void CapturarTodasAsTelasNosDoisTemas()
    {
        AplicarTema("escuro");
        CapturarTodasAsTelas("escuro");

        AplicarTema("claro");
        CapturarTodasAsTelas("claro");
    }

    [Fact]
    public void CapturarDialogosNosDoisTemas()
    {
        AplicarTema("escuro");
        CapturarDialogos("escuro");
        CapturarDialogoEdicao("escuro");

        AplicarTema("claro");
        CapturarDialogos("claro");
        CapturarDialogoEdicao("claro");
    }

    [Fact]
    public void CapturarCalendarioNosDoisTemas()
    {
        AplicarTema("escuro");
        CapturarCalendario("escuro");

        AplicarTema("claro");
        CapturarCalendario("claro");
    }

    // ── apoio ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Regressão de contraste (o calendário chegou a ficar transparente/ilegível
    /// no tema escuro): amostra pixels da captura recém-gerada e exige as cores
    /// da paleta no cartão do popup, na célula do dia de hoje e no campo de data.
    /// </summary>
    private void VerificarCoresDoCalendario(string sufixo, AutomationElement popup, AutomationElement seletor)
    {
        bool escuro = sufixo == "escuro";
        var corCard = escuro ? System.Drawing.Color.FromArgb(0x1B, 0x1C, 0x20) : System.Drawing.Color.FromArgb(0xFF, 0xFF, 0xFF);
        var corHoje = escuro ? System.Drawing.Color.FromArgb(0x1F, 0x2A, 0x40) : System.Drawing.Color.FromArgb(0xE6, 0xEB, 0xFF);
        var corCampo = escuro ? System.Drawing.Color.FromArgb(0x17, 0x18, 0x1C) : System.Drawing.Color.FromArgb(0xFF, 0xFF, 0xFF);

        var retJanela = _janela.BoundingRectangle;

        // margem interna do cartão do popup (padding entre a borda e a grade)
        var calendario = popup.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Calendar))
            ?? throw new InvalidOperationException("calendário não encontrado no popup");
        var retCalendario = calendario.BoundingRectangle;

        // célula do dia de hoje: fundo BrushAccentSoft (amostra fora do número).
        // O casamento é pela data completa (dia + mês + ano): a grade mostra os
        // dias do mês anterior/seguinte e casar só por dia/ano pega a célula errada.
        var hoje = DateTime.Today;
        var celulaHoje = Calendario.CelulaDoDia(popup, hoje)
            ?? throw new InvalidOperationException($"célula do dia {hoje:dd/MM/yyyy} não encontrada no calendário");
        var retHoje = celulaHoje.BoundingRectangle;

        // campo de data na janela principal: fundo BrushFieldBg (lado direito, sem texto)
        var botaoCampo = seletor.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Button))
            ?? throw new InvalidOperationException("botão de data não encontrado");
        var retCampo = botaoCampo.BoundingRectangle;

        // Capture() do popup devolve a região da janela principal: capturar a
        // própria janela garante uma única referência de coordenadas
        using var captura = CapturarQuando(_janela, bmp =>
            PixelDoBitmap(bmp, retJanela, retCalendario.Left - 4, retCalendario.Top + retCalendario.Height / 2) == corCard
            && PixelDoBitmap(bmp, retJanela, retHoje.Left + retHoje.Width * 0.12, retHoje.Top + retHoje.Height / 2) == corHoje
            && PixelDoBitmap(bmp, retJanela, retCampo.Right - 12, retCampo.Top + retCampo.Height / 2) == corCampo);

        Assert.Equal(corCard, PixelDoBitmap(captura, retJanela,
            retCalendario.Left - 4, retCalendario.Top + retCalendario.Height / 2));
        Assert.Equal(corHoje, PixelDoBitmap(captura, retJanela,
            retHoje.Left + retHoje.Width * 0.12, retHoje.Top + retHoje.Height / 2));
        Assert.Equal(corCampo, PixelDoBitmap(captura, retJanela,
            retCampo.Right - 12, retCampo.Top + retCampo.Height / 2));
    }

    /// <summary>Repete a captura enquanto a condição visual ainda não apareceu
    /// (pintura assíncrona após troca de tema/diálogo), sem sleep fixo.</summary>
    private static System.Drawing.Bitmap CapturarQuando(Window janela, Func<System.Drawing.Bitmap, bool> condicao)
    {
        System.Drawing.Bitmap? ultima = null;
        Retry.WhileTrue(
            () =>
            {
                ultima?.Dispose();
                ultima = janela.Capture();
                return !condicao(ultima);
            },
            TimeSpan.FromSeconds(5),
            ignoreException: true);
        return ultima!;
    }

    /// <summary>Amostra um pixel de tela na captura da janela, convertendo
    /// coordenadas (com escala de DPI entre o retângulo UIA e o bitmap).</summary>
    private static System.Drawing.Color PixelDoBitmap(
        System.Drawing.Bitmap bitmap, System.Drawing.Rectangle janela, double xTela, double yTela)
    {
        double escala = bitmap.Width / janela.Width;
        int x = (int)((xTela - janela.Left) * escala);
        int y = (int)((yTela - janela.Top) * escala);
        return bitmap.GetPixel(
            Math.Min(Math.Max(x, 0), bitmap.Width - 1),
            Math.Min(Math.Max(y, 0), bitmap.Height - 1));
    }

    /// <summary>Varre uma região de tela na captura procurando um pixel dentro
    /// da tolerância da cor esperada (núcleo do glifo chega à cor pura).</summary>
    private static bool RegiaoContemCor(
        System.Drawing.Bitmap bitmap, System.Drawing.Rectangle janela,
        System.Drawing.Rectangle regiaoTela, System.Drawing.Color cor, int tolerancia)
    {
        double escala = bitmap.Width / janela.Width;
        int x0 = (int)((regiaoTela.Left - janela.Left) * escala);
        int x1 = (int)((regiaoTela.Right - janela.Left) * escala);
        int y0 = (int)((regiaoTela.Top - janela.Top) * escala);
        int y1 = (int)((regiaoTela.Bottom - janela.Top) * escala);
        for (int x = Math.Max(0, x0); x <= Math.Min(bitmap.Width - 1, x1); x++)
        {
            for (int y = Math.Max(0, y0); y <= Math.Min(bitmap.Height - 1, y1); y++)
            {
                var c = bitmap.GetPixel(x, y);
                if (Math.Abs(c.R - cor.R) <= tolerancia && Math.Abs(c.G - cor.G) <= tolerancia
                    && Math.Abs(c.B - cor.B) <= tolerancia)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static System.Drawing.Color Cor(byte r, byte g, byte b) => System.Drawing.Color.FromArgb(r, g, b);

    /// <summary>Reduz o retângulo (para amostrar o INTERIOR do texto, longe da
    /// borda do controle — que pode ter a mesma cor do estado).</summary>
    private static System.Drawing.Rectangle Reduzir(System.Drawing.Rectangle r, double fator)
    {
        int dx = (int)(r.Width * fator / 2);
        int dy = (int)(r.Height * fator / 2);
        return new System.Drawing.Rectangle(r.Left + dx, r.Top + dy, r.Width - 2 * dx, r.Height - 2 * dy);
    }

    /// <summary>
    /// Regressão de cores dos alternadores Entrada/Saída (SF-025 estendido —
    /// o texto do estado marcado chegou a renderizar PRETO no modo escuro):
    /// o texto do toggle SELECIONADO deve ter a cor do estado (verde) e o não
    /// selecionado NÃO pode ter a cor de um estado alheio.
    /// </summary>
    private void VerificarCoresToggles(Window dialogo, string sufixo)
    {
        bool escuro = sufixo == "escuro";
        var corSelecionado = escuro ? Cor(0x4C, 0xC3, 0x8A) : Cor(0x15, 0x80, 0x3D);
        var corNaoSelecionado = escuro ? Cor(0xA3, 0xA7, 0xB0) : Cor(0x5D, 0x68, 0x80);

        var retJanela = dialogo.BoundingRectangle;

        var entrada = dialogo.FindFirstDescendant(cf => cf.ByName("Entrada"))
            ?? throw new InvalidOperationException("toggle 'Entrada' não encontrado");
        var interiorEntrada = Reduzir(entrada.BoundingRectangle, 0.3);

        var saida = dialogo.FindFirstDescendant(cf => cf.ByName("Saída"))
            ?? throw new InvalidOperationException("toggle 'Saída' não encontrado");
        var interiorSaida = Reduzir(saida.BoundingRectangle, 0.3);

        using var captura = CapturarQuando(dialogo, bmp =>
            RegiaoContemCor(bmp, retJanela, interiorEntrada, corSelecionado, 12)
            && RegiaoContemCor(bmp, retJanela, interiorSaida, corNaoSelecionado, 12));

        Assert.True(RegiaoContemCor(captura, retJanela, interiorEntrada, corSelecionado, 12),
            $"texto do toggle selecionado ('Entrada') não está na cor do estado ({corSelecionado}) - " +
            "regressão de template (SF-025 estendido)");
        Assert.False(RegiaoContemCor(captura, retJanela, interiorSaida, corSelecionado, 12),
            "toggle não selecionado herdou a cor de um estado alheio (verde)");
        Assert.True(RegiaoContemCor(captura, retJanela, interiorSaida, corNaoSelecionado, 12),
            "toggle não selecionado perdeu a cor de texto secundária");
    }

    /// <summary>Regressão das cores dos botões do diálogo de edição: Excluir
    /// vermelho (chegou a renderizar na cor de texto comum) e Salvar branco
    /// sobre o accent (chegou a renderizar azul-marinho no tema claro).</summary>
    private void VerificarCoresBotoesEdicao(Window dialogo, string sufixo)
    {
        bool escuro = sufixo == "escuro";
        var corExcluir = escuro ? Cor(0xF0, 0x70, 0x7A) : Cor(0xD1, 0x34, 0x38);
        var corPrimario = escuro ? Cor(0xFF, 0xFF, 0xFF) : Cor(0xFF, 0xFF, 0xFF);

        var retJanela = dialogo.BoundingRectangle;

        var excluir = dialogo.FindFirstDescendant(cf => cf.ByAutomationId("BotaoExcluir"))
            ?? throw new InvalidOperationException("botão Excluir não encontrado");
        var interiorExcluir = Reduzir(excluir.BoundingRectangle, 0.3);

        var salvar = Retry.WhileNull(() => dialogo.FindFirstDescendant(cf => cf.ByName("Atualizar"))
                ?? dialogo.FindFirstDescendant(cf => cf.ByName("Salvar")),
            TimeSpan.FromSeconds(5), ignoreException: true).Result
            ?? throw new InvalidOperationException("botão Salvar/Atualizar não encontrado");
        var interiorSalvar = Reduzir(salvar.BoundingRectangle, 0.3);

        using var captura = CapturarQuando(dialogo, bmp =>
            RegiaoContemCor(bmp, retJanela, interiorExcluir, corExcluir, 12)
            && RegiaoContemCor(bmp, retJanela, interiorSalvar, corPrimario, 12));

        Assert.True(RegiaoContemCor(captura, retJanela, interiorExcluir, corExcluir, 12),
            "texto do botão Excluir não está vermelho - regressão SF-025 estendido");
        Assert.True(RegiaoContemCor(captura, retJanela, interiorSalvar, corPrimario, 12),
            "texto do botão primário não está branco sobre o accent - regressão SF-025 estendido");
    }

    /// <summary>Abre o calendário do filtro de transações e fotografa o popup
    /// (janela de topo separada do processo, como em DataTransacoesTests).</summary>
    private void CapturarCalendario(string sufixo)
    {
        // recria a view (clicar no próprio RadioButton já marcado não dispara
        // AoNavegar): garante popup recém-instanciado em cada tema
        Navegar("NavInicio");
        Navegar("NavTransacoes");
        var seletor = Buscar("DataInicio")
            ?? throw new InvalidOperationException("seletor de data não encontrado");
        seletor.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Button))!
            .AsButton().Invoke();

        var app = FlaUI.Core.Application.Attach(_processo);
        var popup = Retry.WhileNull(() => app.GetAllTopLevelWindows(_automation)
                .FirstOrDefault(w => !w.Properties.IsOffscreen.ValueOrDefault
                    && w.FindAllDescendants(
                        cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Calendar)).Length > 0),
            TimeSpan.FromSeconds(5), ignoreException: true).Result
            ?? throw new InvalidOperationException("popup do calendário não abriu");
        CapturarJanela(popup, $"10-calendario-{sufixo}");
        VerificarCoresDoCalendario(sufixo, popup, seletor);

        // visão de meses: clicar no cabeçalho ("mês de ano" em pt-BR) alterna o modo
        var cabecalhoMesAno = DateTime.Today.ToString("MMMM 'de' yyyy", new System.Globalization.CultureInfo("pt-BR"));
        var cabecalho = popup.FindFirstDescendant(cf => cf.ByName(cabecalhoMesAno))
            ?? throw new InvalidOperationException($"cabeçalho do calendário ({cabecalhoMesAno}) não encontrado");
        if (cabecalho is not null)
        {
            cabecalho.AsButton().Invoke();
            // os botões de mês se expõem como "janeiro de 2026" (data completa)
            var janeiro = Retry.WhileNull(() => popup.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Button))
                    .FirstOrDefault(b => (b.Properties.Name.ValueOrDefault ?? "").StartsWith("janeiro")),
                TimeSpan.FromSeconds(5), ignoreException: true).Result;
            if (janeiro is null)
            {
                var nomes = popup.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Button))
                    .Select(b => b.Properties.Name.ValueOrDefault)
                    .Where(n => !string.IsNullOrEmpty(n));
                throw new InvalidOperationException(
                    $"visão de meses não abriu ao clicar no cabeçalho; botões visíveis: {string.Join(", ", nomes)}");
            }

            CapturarJanela(popup, $"11-calendario-meses-{sufixo}");
        }

        FecharCalendario(seletor);
    }

    private void CapturarTodasAsTelas(string sufixo)
    {
        CapturarTelaAtual($"01-dashboard-{sufixo}");
        Navegar("NavTransacoes");
        CapturarTelaAtual($"02-transacoes-{sufixo}");
        Navegar("NavMetas");
        CapturarTelaAtual($"03-metas-{sufixo}");
        Navegar("NavCartoes");
        CapturarTelaAtual($"04-cartao-{sufixo}");
        Navegar("NavEmprestimos");
        CapturarTelaAtual($"05-emprestimos-{sufixo}");
        Navegar("NavInicio");
    }

    private void CapturarDialogos(string sufixo)
    {
        Navegar("NavTransacoes");
        var transacao = AbrirDialogo("+ Nova transação");
        CapturarJanela(transacao, $"06-dialogo-nova-transacao-{sufixo}");
        VerificarCoresToggles(transacao, sufixo);
        FecharDialogo(transacao);

        Navegar("NavInicio");
        var transferencia = AbrirDialogo("Transferir");
        CapturarJanela(transferencia, $"07-dialogo-transferencia-{sufixo}");
        FecharDialogo(transferencia);

        Navegar("NavMetas");
        var meta = AbrirDialogo("+ Nova meta");
        CapturarJanela(meta, $"08-dialogo-nova-meta-{sufixo}");
        FecharDialogo(meta);

        Navegar("NavInicio");
        var carteiras = AbrirDialogo("Carteiras");
        CapturarJanela(carteiras, $"09-dialogo-carteiras-{sufixo}");
        FecharDialogo(carteiras);
    }

    /// <summary>Diálogo em modo EDIÇÃO (duplo clique na lista), onde o botão
    /// Excluir fica visível — estado não coberto pelas capturas de criação.</summary>
    private void CapturarDialogoEdicao(string sufixo)
    {
        Navegar("NavTransacoes");
        var primeiraLinha = Retry.WhileNull(
                () => _janela.FindFirstDescendant(cf => cf.ByAutomationId("ListaTransacoes"))
                    ?.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.ListItem))
                    .FirstOrDefault(),
            TimeSpan.FromSeconds(5), ignoreException: true).Result
            ?? throw new InvalidOperationException("nenhuma transação na lista para editar");

        // duplo clique abre a edição (MouseDoubleClick da lista) — exige a
        // janela em primeiro plano; caso contrário não injeta entrada.
        // Repete algumas vezes: outro app/foco transitório pode roubar o clique.
        Window? dialogo = null;
        for (int tentativa = 1; tentativa <= 3 && dialogo is null; tentativa++)
        {
            Foco.Exigir(_processo, "duplo clique na lista");
            var retangulo = primeiraLinha.BoundingRectangle;
            FlaUI.Core.Input.Mouse.MoveTo((int)(retangulo.X + retangulo.Width / 2), (int)(retangulo.Y + retangulo.Height / 2));
            FlaUI.Core.Input.Mouse.DoubleClick(FlaUI.Core.Input.MouseButton.Left);

            dialogo = Retry.WhileNull(() => _janela.ModalWindows.FirstOrDefault(),
                TimeSpan.FromSeconds(3), ignoreException: true).Result;
        }

        if (dialogo is null)
        {
            throw new InvalidOperationException("diálogo de edição não abriu");
        }
        CapturarJanela(dialogo, $"12-dialogo-editar-transacao-{sufixo}");
        VerificarCoresBotoesEdicao(dialogo, sufixo);

        dialogo.FindFirstDescendant(cf => cf.ByName("Cancelar"))?.AsButton().Invoke();
        AguardarFecharDialogo();
    }

    private void AguardarFecharDialogo()
    {
        Retry.WhileNull(() => _janela.ModalWindows.Length == 0 ? (bool?)true : null,
            TimeSpan.FromSeconds(3), ignoreException: true);
    }

    /// <summary>Alterna o tema pelo próprio app até alcançar o desejado
    /// (lê o settings.json que o aplicativo grava).</summary>
    private void AplicarTema(string desejado)
    {
        string rotuloEsperado = desejado == "escuro" ? "Tema claro" : "Tema escuro";

        for (int tentativa = 0; tentativa < 3 && LerTema() != desejado; tentativa++)
        {
            Buscar("BotaoTema")!.Patterns.Invoke.Pattern.Invoke();
            Retry.WhileTrue(() => LerTema() != desejado, TimeSpan.FromSeconds(3));
        }

        Assert.Equal(desejado, LerTema());

        // Salvar() grava o arquivo antes de aplicar a paleta e atualizar o rótulo:
        // espera o rótulo refletir o tema para não capturar a tela ainda com o anterior
        Retry.WhileNull(
            () => Buscar("TextoTema")?.Properties.Name.ValueOrDefault == rotuloEsperado ? true : (bool?)null,
            TimeSpan.FromSeconds(5), ignoreException: true);
        Assert.Equal(rotuloEsperado, Buscar("TextoTema")?.Properties.Name.ValueOrDefault);
        _janela.SetForeground();
    }

    private string LerTema()
    {
        if (!File.Exists(_caminhoConfig))
        {
            return "sistema";
        }

        var texto = File.ReadAllText(_caminhoConfig);
        return texto.Contains("\"escuro\"") ? "escuro"
            : texto.Contains("\"claro\"") ? "claro"
            : "sistema";
    }

    private void PopularBancoDeExemplo(string caminho)
    {
        using var db = new Database(caminho);
        db.Initialize();
        var repo = new TransacaoRepository(db);
        var metaRepo = new MetaRepository(db);
        var carteiraRepo = new CarteiraRepository(db);
        var cartaoRepo = new CartaoCreditoRepository(db);
        var emprestimoRepo = new EmprestimoRepository(db);
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        carteiraRepo.AtualizarSaldoInicial(Database.CarteiraBancoId, 3500_00);
        carteiraRepo.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 180_00);
        repo.Inserir(new Transacao(Guid.NewGuid(), "Salário", "empresa", 4200_00,
            TipoTransacao.Entrada, hoje.AddDays(-5), null, Categoria.Salario, Database.CarteiraBancoId));
        repo.Inserir(new Transacao(Guid.NewGuid(), "Aluguel", "", 1200_00,
            TipoTransacao.Saida, hoje.AddDays(-4), null, Categoria.Aluguel, Database.CarteiraBancoId));
        repo.Inserir(new Transacao(Guid.NewGuid(), "Supermercado", "compras do mês", 450_00,
            TipoTransacao.Saida, hoje.AddDays(-2), null, Categoria.Alimentacao, Database.CarteiraBancoId));
        repo.Inserir(new Transacao(Guid.NewGuid(), "Freela", "", 800_00,
            TipoTransacao.Entrada, hoje.AddDays(-1), null, Categoria.Outros, Database.CarteiraDinheiroFisicoId));

        // metas nas três faixas de cor da barra de progresso
        metaRepo.Inserir(new Meta(Guid.NewGuid(), "Notebook novo", 5000_00, 2100_00));   // 42% — vermelho
        metaRepo.Inserir(new Meta(Guid.NewGuid(), "Viagem de férias", 3000_00, 2750_00)); // 92% — verde
        metaRepo.Inserir(new Meta(Guid.NewGuid(), "Reserva de emergência", 8000_00, 4800_00)); // 60% — laranja

        // compras: vencida (vermelho), próxima (laranja), distante (verde)
        cartaoRepo.Inserir(new CompraCartaoCredito(Guid.NewGuid(), "Notebook", 4800_00, 12, hoje.AddDays(3), 4));
        cartaoRepo.Inserir(new CompraCartaoCredito(Guid.NewGuid(), "Curso", 600_00, 6, hoje.AddDays(20)));
        cartaoRepo.Inserir(new CompraCartaoCredito(Guid.NewGuid(), "Fone", 250_00, 2, hoje.AddDays(-2), 1));

        emprestimoRepo.Inserir(new Emprestimo(Guid.NewGuid(), TipoEmprestimo.Emprestei, "Ana", 200_00, hoje.AddDays(10)));
        emprestimoRepo.Inserir(new Emprestimo(Guid.NewGuid(), TipoEmprestimo.PediEmprestado, "Carlos", 150_00, hoje.AddDays(-3)));
    }

    private void Navegar(string navId)
    {
        var botao = Retry.WhileNull(() => _janela.FindFirstDescendant(cf => cf.ByAutomationId(navId)),
            TimeSpan.FromSeconds(10), ignoreException: true).Result!;

        for (int tentativa = 1; tentativa <= 3; tentativa++)
        {
            // ativação via UIA, nunca SendInput: com o usuário ativo na máquina,
            // SendInput clicaria na janela que estiver em primeiro plano
            _janela.SetForeground();
            UiA.Invocar(botao);

            // navegação confirmada quando a tela alvo aparece; a primeira
            // exibição de uma visão pesa (montagem + dados), então aguarda
            var alvo = navId switch
            {
                "NavTransacoes" => "Todas as transações",
                "NavMetas" => "Metas",
                "NavCartoes" => "Cartão de crédito",
                "NavEmprestimos" => "Emprestei pra alguém",
                _ => "Transações recentes"
            };

            var encontrada = Retry.WhileNull(
                () => _janela.FindFirstDescendant(cf => cf.ByName(alvo)),
                TimeSpan.FromSeconds(5), ignoreException: true).Result;

            if (encontrada is not null)
            {
                return;
            }
        }

        throw new InvalidOperationException("navegação para " + navId + " não aplicou");
    }

    /// <summary>Há uma janela de topo com um calendário visível?</summary>
    private bool CalendarioAberto()
        => FlaUI.Core.Application.Attach(_processo).GetAllTopLevelWindows(_automation)
            .Any(w => !w.Properties.IsOffscreen.ValueOrDefault
                && w.FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Calendar)).Length > 0);

    /// <summary>Fecha o popup do calendário alternando o botão seletor, que abre/fecha
    /// o popup — não injeta teclado, funciona em qualquer sessão.</summary>
    private void FecharCalendario(AutomationElement seletor)
    {
        for (int i = 0; i < 3 && CalendarioAberto(); i++)
        {
            seletor.FindFirstDescendant(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Button))
                ?.AsButton().Invoke();
            Retry.WhileTrue(CalendarioAberto, TimeSpan.FromSeconds(2));
        }
    }

    private Window AbrirDialogo(string botao)
    {
        BuscarPorNome(botao)!.AsButton().Invoke();
        return Retry.WhileNull(() => _janela.ModalWindows.FirstOrDefault(),
            TimeSpan.FromSeconds(5), ignoreException: true).Result!;
    }

    private void FecharDialogo(Window dialogo)
    {
        dialogo.FindFirstDescendant(cf => cf.ByName("Cancelar"))?.AsButton().Invoke();
        AguardarFecharDialogo();
    }

    private AutomationElement? Buscar(string automationId)
    {
        return Retry.WhileNull(() => _janela.FindFirstDescendant(cf => cf.ByAutomationId(automationId)),
            TimeSpan.FromSeconds(10), ignoreException: true).Result;
    }

    private AutomationElement? BuscarPorNome(string nome)
    {
        return Retry.WhileNull(() => _janela.FindFirstDescendant(cf => cf.ByName(nome)),
            TimeSpan.FromSeconds(10), ignoreException: true).Result;
    }

    private void CapturarTelaAtual(string nomeArquivo)
    {
        _janela.SetForeground();

        // a arvore UIA muda antes do repaint: repete a captura enquanto a
        // imagem for identica a uma tela ja capturada (evita foto atrasada)
        (byte[] Bytes, string Hash, int Largura, int Altura)? nova = Retry.WhileNull<(byte[] Bytes, string Hash, int Largura, int Altura)?>(() =>
        {
            using var bitmap = _janela.Capture();
            using var memoria = new MemoryStream();
            bitmap.Save(memoria, ImageFormat.Png);
            byte[] bytes = memoria.ToArray();
            string hash = Convert.ToHexString(SHA256.HashData(bytes));
            return _capturasVistas.Contains(hash)
                ? null
                : (bytes, hash, bitmap.Width, bitmap.Height);
        }, TimeSpan.FromSeconds(3), ignoreException: true).Result;

        if (nova is null)
        {
            using var bitmap = _janela.Capture();
            using var memoria = new MemoryStream();
            bitmap.Save(memoria, ImageFormat.Png);
            byte[] bytes = memoria.ToArray();
            nova = (bytes, Convert.ToHexString(SHA256.HashData(bytes)), bitmap.Width, bitmap.Height);
        }

        var captura = nova.Value;
        File.WriteAllBytes(Path.Combine(_pastaCapturas, nomeArquivo + ".png"), captura.Bytes);
        _capturasVistas.Add(captura.Hash);
        _saida.WriteLine($"captura: {nomeArquivo}.png ({captura.Largura}x{captura.Altura})");
    }

    private void CapturarJanela(Window janela, string nomeArquivo)
    {
        janela.SetForeground();
        // PrintWindow (via Capture): fotografa o conteúdo da janela mesmo com
        // outras janelas sobrepostas - imune ao uso simultâneo da máquina.
        using var bitmap = janela.Capture();
        bitmap.Save(Path.Combine(_pastaCapturas, nomeArquivo + ".png"), ImageFormat.Png);
        _saida.WriteLine($"captura: {nomeArquivo}.png ({bitmap.Width}x{bitmap.Height})");
    }

    public void Dispose()
    {
        try
        {
            if (!_processo.HasExited)
            {
                _processo.Kill(entireProcessTree: true);
                // libera o mutex de instância única antes do próximo teste
                _processo.WaitForExit(5000);
            }
        }
        catch
        {
        }

        _automation.Dispose();
        _processo.Dispose();
        try
        {
            Directory.Delete(_dirTemp, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
