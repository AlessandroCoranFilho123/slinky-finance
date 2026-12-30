using System.Diagnostics;
using System.Runtime.InteropServices;
using FlaUI.Core.Tools;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Guarda para injeção de entrada crua (mouse/teclado via SendInput): só injeta
/// quando a janela em primeiro plano pertence ao processo do aplicativo sob
/// teste. Fora disso, lança exceção em vez de entregar cliques/teclas à janela
/// do usuário que estiver ativa — SendInput nunca mira coordenadas específicas:
/// sempre atinge a janela em primeiro plano.
/// </summary>
internal static class Foco
{
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);

    /// <summary>Garante que a janela do processo <paramref name="processo"/> está em
    /// primeiro plano; caso contrário lança <see cref="InvalidOperationException"/>
    /// e nenhuma entrada é injetada. Não altera o foco: quem chama decide como
    /// ativar a janela (um SetForegroundWindow aqui poderia tirar a ativação do
    /// diálogo modal e quebrar o teste que se seguisse).</summary>
    public static void Exigir(Process processo, string operacao)
    {
        // a ativação da janela é assíncrona no Windows: aguarda o processo vir
        // para primeiro plano antes de decidir, sem jamais injetar entrada no
        // processo errado se outra janela permanecer ativa
        bool emPrimeiroPlano = Retry.WhileNull(
            () => EstaEmPrimeiroPlano(processo) ? true : (bool?)null,
            TimeSpan.FromSeconds(3),
            ignoreException: true).Result ?? false;

        if (!emPrimeiroPlano)
        {
            processo.Refresh();
            IntPtr fg = GetForegroundWindow();
            GetWindowThreadProcessId(fg, out uint pid);
            throw new InvalidOperationException(
                $"{operacao}: a janela recebendo entrada não é do SlinkyFinance " +
                $"(pid em primeiro plano: {pid}, pid do app: {processo.Id}). " +
                "Entrada crua não foi injetada para não interferir no que estiver aberto na máquina.");
        }
    }

    private static bool EstaEmPrimeiroPlano(Process processo)
    {
        IntPtr fg = GetForegroundWindow();
        if (fg == IntPtr.Zero)
        {
            return false;
        }

        GetWindowThreadProcessId(fg, out uint pid);
        return pid == (uint)processo.Id;
    }
}
