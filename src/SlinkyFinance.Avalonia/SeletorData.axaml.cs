using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace SlinkyFinance.Avalonia;

/// <summary>
/// Seletor de data por calendário (equivalente ao <c>Views/SeletorData</c> WPF): um botão que
/// exibe a data selecionada e abre um calendário em popup ao clicar (sem digitação de texto).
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

    // Evita que a sincronização programática do calendário (ao abrir o popup) seja tratada
    // como clique do usuário — os eventos de propriedade do Avalonia são síncronos.
    private bool _sincronizando;

    public SeletorData()
    {
        InitializeComponent();

        // Lambda: o compilador infere o tipo do argumento de SelectedDatesChanged.
        Calendario.SelectedDatesChanged += (_, _) =>
        {
            if (_sincronizando)
            {
                return;
            }

            DataSelecionada = Calendario.SelectedDate;
            PopupCalendario.IsOpen = false;
            AtualizarTexto();
            DataAlterada?.Invoke(this, EventArgs.Empty);
        };

        AtualizarTexto();
    }

    private void AbrirCalendario(object? sender, RoutedEventArgs e)
    {
        _sincronizando = true;
        Calendario.DisplayDate = DataSelecionada ?? DateTime.Today;
        Calendario.SelectedDate = DataSelecionada;
        _sincronizando = false;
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
