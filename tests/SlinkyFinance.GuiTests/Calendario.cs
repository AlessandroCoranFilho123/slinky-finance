using System.Globalization;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Definitions;

namespace SlinkyFinance.GuiTests;

/// <summary>
/// Localiza a célula de um dia no calendário WPF. O peer do CalendarDayButton
/// expõe o dia por extenso na cultura do aplicativo ("segunda-feira, 28 de
/// dezembro de 2026"). Casar apenas por "dia + ano" é ambíguo: a grade mostra
/// também os dias do mês anterior e do seguinte (a grade de dezembro/2026 tem
/// 29/11 e 30/11 antes do dia 1), então o primeiro casamento poderia ser um
/// dia fora do mês — o teste selecionaria/amostraria a célula errada.
/// </summary>
internal static class Calendario
{
    private static readonly CultureInfo PtBr = new("pt-BR");

    public static AutomationElement? CelulaDoDia(AutomationElement calendario, DateTime dia)
    {
        string mes = PtBr.DateTimeFormat.GetMonthName(dia.Month);
        string fragmento = $" {dia.Day} de {mes} de {dia.Year}";

        return calendario
            .FindAllDescendants(cf => cf.ByControlType(ControlType.Button))
            .FirstOrDefault(b => (b.Properties.Name.ValueOrDefault ?? "")
                .Contains(fragmento, StringComparison.OrdinalIgnoreCase));
    }
}
