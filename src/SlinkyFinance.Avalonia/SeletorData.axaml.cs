using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace SlinkyFinance.Avalonia;

/// <summary>
/// Seletor de data por calendário (equivalente ao <c>Views/SeletorData</c> WPF): um botão que
/// exibe a data selecionada e abre um calendário compacto em popup ao clicar (sem digitação).
/// </summary>
public partial class SeletorData : UserControl
{
    public static readonly StyledProperty<DateTime?> DataSelecionadaProperty =
        AvaloniaProperty.Register<SeletorData, DateTime?>(nameof(DataSelecionada));

    /// <summary>Data selecionada (<c>null</c> = "Selecione uma data").</summary>
    public DateTime? DataSelecionada
    {
        get => GetValue(DataSelecionadaProperty);
        set => SetValue(DataSelecionadaProperty, value);
    }

    /// <summary>Disparada quando a data muda por interação do usuário (a view reage aplicando
    /// os filtros, por exemplo).</summary>
    public event EventHandler? DataAlterada;

    public SeletorData()
    {
        InitializeComponent();

        // DataEscolhida só dispara em clique do usuário (DefinirSelecionada é programático).
        Calendario.DataEscolhida += (_, data) =>
        {
            DataSelecionada = data;
            PopupCalendario.IsOpen = false;
            AtualizarTexto();
            DataAlterada?.Invoke(this, EventArgs.Empty);
        };

        AtualizarTexto();
    }

    private void AbrirCalendario(object? sender, RoutedEventArgs e)
    {
        // Sincroniza o calendário com a data atual (navega para o mês dela) e abre o popup.
        Calendario.DefinirSelecionada(DataSelecionada);
        PopupCalendario.IsOpen = true;
    }

    private void AtualizarTexto()
    {
        DateTime? valor = DataSelecionada;
        TextoData.Text = valor is null
            ? "Selecione uma data"
            : valor.Value.ToString("dd/MM/yyyy");
    }
}
