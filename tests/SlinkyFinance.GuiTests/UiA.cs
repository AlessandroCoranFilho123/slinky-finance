using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Exceptions;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Ativação de controles por UIA, sem injetar entrada do SO (SendInput):
/// default action do LegacyIAccessible (RadioButtons do WPF expõem o default
/// action, não Invoke) com fallback para o padrão Invoke. Funciona mesmo com
/// outra janela em primeiro plano — diferente de clicar por coordenadas.
/// No runner de CI o controle pode aparecer na árvore antes de ficar
/// habilitado (janela carregando, troca de tema, transição de diálogo);
/// por isso espera e repete enquanto o UIA responder ELEMENTNOTENABLED
/// (0x80040200).
/// </summary>
internal static class UiA
{
    private const int Tentativas = 20;
    private const int IntervaloMs = 250;

    public static void Invocar(AutomationElement elemento)
    {
        Exception? ultima = null;
        for (int tentativa = 1; tentativa <= Tentativas; tentativa++)
        {
            try
            {
                if (!elemento.IsEnabled)
                {
                    Thread.Sleep(IntervaloMs);
                    continue;
                }

                if (elemento.Patterns.LegacyIAccessible.IsSupported)
                {
                    elemento.Patterns.LegacyIAccessible.Pattern.DoDefaultAction();
                    return;
                }

                elemento.AsButton().Invoke();
                return;
            }
            catch (ElementNotEnabledException ex)
            {
                ultima = ex;
            }
            catch (COMException ex) when (ex.HResult == unchecked((int)0x80040200))
            {
                ultima = ex;
            }

            Thread.Sleep(IntervaloMs);
        }

        throw new InvalidOperationException(
            "elemento permaneceu desabilitado para ativação UIA após " + Tentativas + " tentativas", ultima);
    }
}
