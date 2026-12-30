using System.Runtime.InteropServices;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Exceptions;
using FlaUI.Core.Tools;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Ativação de controles por UIA, sem injetar entrada do SO (SendInput):
/// default action do LegacyIAccessible (RadioButtons do WPF expõem o default
/// action, não Invoke) com fallback para o padrão Invoke. Funciona mesmo com
/// outra janela em primeiro plano - diferente de clicar por coordenadas.
/// No runner de CI o controle pode aparecer na árvore antes de ficar
/// habilitado (janela carregando, troca de tema, transição de diálogo);
/// por isso espera e repete enquanto o UIA responder ELEMENTNOTENABLED
/// (0x80040200).
/// </summary>
internal static class UiA
{
    private static readonly TimeSpan LimiteEspera = TimeSpan.FromSeconds(5);

    public static void Invocar(AutomationElement elemento)
    {
        Exception? ultima = null;
        bool? ativado = Retry.WhileNull<bool?>(
            () =>
            {
                try
                {
                    if (!elemento.IsEnabled)
                    {
                        return null;
                    }

                    if (elemento.Patterns.LegacyIAccessible.IsSupported)
                    {
                        elemento.Patterns.LegacyIAccessible.Pattern.DoDefaultAction();
                        return true;
                    }

                    elemento.AsButton().Invoke();
                    return true;
                }
                catch (ElementNotEnabledException ex)
                {
                    ultima = ex;
                    return null;
                }
                catch (COMException ex) when (ex.HResult == unchecked((int)0x80040200))
                {
                    ultima = ex;
                    return null;
                }
            },
            LimiteEspera,
            ignoreException: true).Result;

        if (ativado != true)
        {
            throw new InvalidOperationException(
                "elemento permaneceu desabilitado para ativação UIA até o tempo limite", ultima);
        }
    }
}
