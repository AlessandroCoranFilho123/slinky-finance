using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Avalonia;
using Avalonia.Styling;
using Microsoft.Win32;
using SlinkyFinance.Data;

namespace SlinkyFinance.Avalonia;

public enum TemaApp
{
    Sistema,
    Claro,
    Escuro
}

/// <summary>
/// Gerencia o tema visual (claro/escuro) da UI Avalonia, com persistência em
/// <c>settings.json</c> e detecção do tema do sistema. Espelha o <c>Themes/TemaManager.cs</c>
/// WPF, mas a detecção do sistema é multiplataforma: Registry no Windows e
/// <c>gsettings</c> no Linux (melhor esforço, cai para claro quando indisponível).
///
/// O caminho de configuração usa <see cref="Database.PastaConfig"/>: no Windows coincide com
/// <c>%APPDATA%\SlinkyFinance</c> (mesmo arquivo da UI WPF); no Linux segue
/// <c>XDG_CONFIG_HOME/SlinkyFinance</c> (ou <c>~/.config/SlinkyFinance</c>).
/// </summary>
public static class TemaManager
{
    // internal (e não private) para os testes isolarem o caminho do arquivo sem tocar no
    // diretório de configuração real (mesma razão do TemaManager WPF, SF-007)
    internal static string CaminhoConfig { get; set; } =
        Path.Combine(Database.PastaConfig, "settings.json");

    public static TemaApp TemaSelecionado { get; private set; } = TemaApp.Sistema;

    public static bool TemaEscuroAtivo { get; private set; }

    public static event Action? TemaAlterado;

    public static void Inicializar() => Aplicar(Carregar());

    public static void Aplicar(TemaApp tema)
    {
        TemaSelecionado = tema;
        bool escuro = tema == TemaApp.Escuro || (tema == TemaApp.Sistema && SistemaEmModoEscuro());
        TemaEscuroAtivo = escuro;

        if (Application.Current is not null)
        {
            Application.Current.RequestedThemeVariant = escuro ? ThemeVariant.Dark : ThemeVariant.Light;
        }

        Salvar(tema);
        TemaAlterado?.Invoke();
    }

    public static string RotuloBotaoTema() => TemaEscuroAtivo ? "Tema claro" : "Tema escuro";

    /// <summary>Tema escuro do sistema: Registry (Windows) ou gsettings (Linux); falso por padrão.</summary>
    private static bool SistemaEmModoEscuro()
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                using var chave = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return chave?.GetValue("AppsUseLightTheme") is 0;
            }

            if (OperatingSystem.IsLinux())
            {
                using var processo = Process.Start(new ProcessStartInfo("gsettings",
                    "get org.gnome.desktop.interface color-scheme")
                {
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                });

                if (processo is null || !processo.WaitForExit(1000))
                {
                    return false;
                }

                return processo.StandardOutput.ReadToEnd().Contains("dark", StringComparison.OrdinalIgnoreCase);
            }
        }
        catch
        {
            // plataforma sem detecção disponível (ou gsettings ausente): segue em modo claro
        }

        return false;
    }

    internal static TemaApp Carregar()
    {
        try
        {
            if (!File.Exists(CaminhoConfig))
            {
                return TemaApp.Sistema;
            }

            var config = JsonSerializer.Deserialize<Configuracao>(File.ReadAllText(CaminhoConfig),
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

            return config?.Tema?.ToLowerInvariant() switch
            {
                "claro" => TemaApp.Claro,
                "escuro" => TemaApp.Escuro,
                _ => TemaApp.Sistema
            };
        }
        catch
        {
            return TemaApp.Sistema;
        }
    }

    internal static void Salvar(TemaApp tema)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(CaminhoConfig)!);
            string texto = JsonSerializer.Serialize(new Configuracao(
                tema switch
                {
                    TemaApp.Claro => "claro",
                    TemaApp.Escuro => "escuro",
                    _ => "sistema"
                }));
            File.WriteAllText(CaminhoConfig, texto);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Falha ao salvar preferência não deve interromper o aplicativo (SF-021).
        }
    }

    private sealed record Configuracao(string Tema);
}
