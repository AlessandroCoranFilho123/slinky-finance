namespace SlinkyFinance;

/// <summary>Localizações do usuário sem depender de APIs de UI ou do SO.</summary>
public static class PlatformPaths
{
    public static string DataDirectory => ResolveDirectory(
        OperatingSystem.IsWindows(),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetEnvironmentVariable("XDG_DATA_HOME"),
        UserProfileDirectory(),
        ".local/share");

    public static string ConfigDirectory => ResolveDirectory(
        OperatingSystem.IsWindows(),
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        Environment.GetEnvironmentVariable("XDG_CONFIG_HOME"),
        UserProfileDirectory(),
        ".config");

    internal static string ResolveDirectory(
        bool isWindows,
        string? applicationData,
        string? xdgHome,
        string? userProfile,
        string unixFallback)
    {
        string raiz = isWindows
            ? applicationData ?? Path.Combine(userProfile ?? throw new InvalidOperationException("Perfil do usuário não encontrado"), "AppData", "Roaming")
            : ResolveUnixRoot(xdgHome, userProfile, unixFallback);

        return Path.Combine(raiz, "SlinkyFinance");
    }

    private static string ResolveUnixRoot(string? xdgHome, string? userProfile, string unixFallback)
    {
        if (!string.IsNullOrWhiteSpace(xdgHome) && Path.IsPathRooted(xdgHome))
        {
            return xdgHome;
        }

        string home = userProfile is not null && userProfile.Length > 0
            ? userProfile
            : throw new InvalidOperationException("Perfil do usuário não encontrado");
        return Path.Combine(home, unixFallback.Replace('/', Path.DirectorySeparatorChar));
    }

    private static string UserProfileDirectory() =>
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
}
