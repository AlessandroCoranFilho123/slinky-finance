using System.Diagnostics;
using System.Drawing.Imaging;
using System.IO;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.UIA3;
using Xunit;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// SF-009: banco corrompido deve mostrar mensagem clara e encerrar. Classe
/// PRÓPRIA (sem app prévio na fixture): se outro processo do app estiver vivo,
/// o mutex de instância única mostra "já está em execução" ANTES do bootstrap
/// e o cenário de corrupção nunca é alcançado (bug detectado na auditoria de
/// 15/11/2026 — o teste antigo validava o diálogo errado).
/// </summary>
[Trait("Category", "Captura")]
public class CorrompidoTests
{
    [Fact]
    public void SF009_BancoCorrompido_MostraErroEEncerra()
    {
        var dirTemp = Path.Combine(Path.GetTempPath(), "slinky-corrompido-" + Guid.NewGuid().ToString("N"));
        string pastaDados = Path.Combine(dirTemp, "data");
        string pastaConfig = Path.Combine(dirTemp, "config");
        Directory.CreateDirectory(pastaDados);
        Directory.CreateDirectory(pastaConfig);
        var caminhoBanco = Path.Combine(dirTemp, "corrompido.db");
        File.WriteAllBytes(caminhoBanco, new byte[] { 0xDE, 0xAD, 0xBE, 0xEF, 0x00, 0x01 });

        // Capturas vão para %TEMP% por padrão (não sujam o repositório). Para gerar as
        // imagens de docs/imagens, defina SLINKYFINANCE_CAPTURAS_DIR.
        var pastaCapturas = Environment.GetEnvironmentVariable("SLINKYFINANCE_CAPTURAS_DIR")
            ?? Path.Combine(Path.GetTempPath(), "slinkyfinance-capturas");
        Directory.CreateDirectory(pastaCapturas);

        var psi = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "SlinkyFinance.exe"),
            UseShellExecute = false
        };
        psi.EnvironmentVariables["SLINKYFINANCE_DB_PATH"] = caminhoBanco;
        psi.EnvironmentVariables["SLINKYFINANCE_DATA_DIR"] = pastaDados;
        psi.EnvironmentVariables["SLINKYFINANCE_CONFIG_DIR"] = pastaConfig;
        using var processo = Process.Start(psi)!;
        using var automacao = new UIA3Automation();
        try
        {
            var caixa = Retry.WhileNull(() => Application.Attach(processo)
                    .GetAllTopLevelWindows(automacao)
                    .FirstOrDefault(w => w.Properties.Name.ValueOrDefault == "Slinky Finance"),
                TimeSpan.FromSeconds(20), ignoreException: true).Result
                ?? throw new InvalidOperationException("mensagem de erro não apareceu");

            // o diálogo deve ser o de FALHA DE INICIALIZAÇÃO, não o de instância única
            var textos = string.Join(" ", caixa
                .FindAllDescendants(cf => cf.ByControlType(FlaUI.Core.Definitions.ControlType.Text))
                .Select(t => t.Name));
            Assert.Contains("Falha ao iniciar", textos);

            using (var bitmap = caixa.Capture())
            {
                bitmap.Save(Path.Combine(pastaCapturas, "20-erro-banco-corrompido.png"), ImageFormat.Png);
            }

            caixa.FindFirstDescendant(cf => cf.ByName("OK"))!.AsButton().Invoke();
            Assert.True(processo.WaitForExit(10_000), "processo deve encerrar após o usuário fechar a mensagem (SF-009)");
        }
        finally
        {
            // nunca deixa o processo do cenário de corrupção segurando o mutex
            // de instância única para os testes seguintes
            try
            {
                if (!processo.HasExited)
                {
                    processo.Kill(entireProcessTree: true);
                    processo.WaitForExit(5000);
                }
            }
            catch
            {
                // encerramento best-effort
            }
        }

        try
        {
            Directory.Delete(dirTemp, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
