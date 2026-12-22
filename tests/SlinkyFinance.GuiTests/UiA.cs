using FlaUI.Core.AutomationElements;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Ativação de controles por UIA, sem injetar entrada do SO (SendInput):
/// default action do LegacyIAccessible (RadioButtons do WPF expõem o default
/// action, não Invoke) com fallback para o padrão Invoke. Funciona mesmo com
/// outra janela em primeiro plano — diferente de clicar por coordenadas.
/// </summary>
internal static class UiA
{
    public static void Invocar(AutomationElement elemento)
    {
        if (elemento.Patterns.LegacyIAccessible.IsSupported)
        {
            elemento.Patterns.LegacyIAccessible.Pattern.DoDefaultAction();
            return;
        }
        elemento.AsButton().Invoke();
    }
}
