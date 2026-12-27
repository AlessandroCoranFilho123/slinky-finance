using Avalonia.Controls;

namespace SlinkyFinance.Avalonia;

/// <summary>Ajuda de interação das views Avalonia: abertura de diálogos modais e
/// resolução do item sob o cursor (equivalente ao <c>InteracaoLista</c> WPF).</summary>
public static class InteracaoAvalonia
{
    /// <summary>Abre <paramref name="dialogo"/> como modal (dono = janela raiz de
    /// <paramref name="origem"/>) e devolve o resultado bool: <c>true</c> quando o diálogo
    /// foi salvo/alterado, <c>null/false</c> quando cancelado ou fechado.</summary>
    public static async Task<bool?> AbrirDialogoAsync(this Control origem, Window dialogo)
    {
        Window? owner = TopLevel.GetTopLevel(origem) as Window;
        return owner is null ? null : await dialogo.ShowDialog<bool>(owner);
    }

    /// <summary>Item de lista sob o cursor num <see cref="ListBox"/>: usa o item
    /// selecionado (o duplo clique o seleciona no pointer press). Devolve false quando o
    /// duplo clique caiu em área vazia sem seleção.</summary>
    public static bool ItemSelecionado<T>(ListBox lista, out T? item) where T : class
    {
        item = lista.SelectedItem as T;
        return item is not null;
    }
}
