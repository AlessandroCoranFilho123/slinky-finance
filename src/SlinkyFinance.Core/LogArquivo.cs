namespace SlinkyFinance;

/// <summary>Manutenção do arquivo de log de diagnóstico (compartilhada entre WPF e Avalonia).</summary>
public static class LogArquivo
{
    public const long LimiteBytes = 1_000_000;

    /// <summary>Mantém o log de erros pequeno: acima de ~1MB arquiva e conserva 2 gerações.</summary>
    public static void RotacionarSeNecessario(string caminhoLog)
    {
        var info = new FileInfo(caminhoLog);
        if (!info.Exists || info.Length < LimiteBytes)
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
