using System.Diagnostics;
using System.Runtime.InteropServices;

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
        processo.Refresh();
        IntPtr fg = GetForegroundWindow();
        GetWindowThreadProcessId(fg, out uint pid);
        if (fg == IntPtr.Zero || pid != (uint)processo.Id)
        {
            throw new InvalidOperationException(
                $"{operacao}: a janela recebendo entrada não é do SlinkyFinance " +
                $"(pid em primeiro plano: {pid}, pid do app: {processo.Id}). " +
                "Entrada crua não foi injetada para não interferir no que estiver aberto na máquina.");
        }
    }
}
