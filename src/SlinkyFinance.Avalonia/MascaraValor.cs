using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Input;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

/// <summary>
/// Máscara e formatação compartilhadas dos campos de valor (SF-013/D-03), equivalentes
/// ao <c>Views/MascaraValor.cs</c> WPF.
///
/// O WPF usava <c>PreviewTextInput</c>; no Avalonia o equivalente é o evento
/// <see cref="InputElement.TextInput"/> (<see cref="TextInputEventArgs"/>), também
/// interceptado aqui. A formatação ao perder o foco usa <c>LostFocus</c>
/// (<see cref="FocusChangedEventArgs"/>). A validação definitiva continua no salvar
/// (<see cref="ValorMonetario.ParseCentavos"/>), que recusa texto inválido com mensagem
/// em pt-BR — colar texto fora do padrão é bloqueado nessa etapa, como no WPF.
/// </summary>
public static partial class MascaraValor
{
    [GeneratedRegex("^[0-9.,]*$")]
    private static partial Regex PadraoDigitos();

    public static void ValidarDigito(object? sender, TextInputEventArgs e)
    {
        e.Handled = !PadraoDigitos().IsMatch(e.Text ?? "");
    }

    /// <summary>Reformata o campo para o padrão pt-BR ao perder o foco; texto inválido é
    /// mantido para o usuário corrigir (o salvar recusa).</summary>
    public static void FormatarAoSair(object? sender, FocusChangedEventArgs e)
    {
        if (sender is TextBox campo)
        {
            Formatar(campo);
        }
    }

    public static void Formatar(TextBox campo)
    {
        string texto = campo.Text ?? "";
        if (texto.Length == 0)
        {
            return;
        }

        try
        {
            long centavos = ValorMonetario.ParseCentavos(texto);
            campo.Text = (centavos / 100m).ToString("N2", Formatacao.CulturaBr);
        }
        catch (ArgumentException)
        {
            // deixa o usuário corrigir o texto inválido
        }
    }
}
