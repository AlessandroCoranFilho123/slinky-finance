using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia.Dialogos;

public partial class TransferenciaDialog : Window
{
    private readonly Servicos? _servicos;

    public TransferenciaDialog()
    {
        InitializeComponent();
    }

    public TransferenciaDialog(Servicos servicos) : this()
    {
        _servicos = servicos;
        Icone.Source = Icones.CarregarDeDialogo("transacao.png");

        ComboOrigem.ItemsSource = servicos.Carteiras.ListarCarteiras();
        ComboDestino.ItemsSource = servicos.Carteiras.ListarCarteiras();
        ComboOrigem.SelectedItem = ((List<Carteira>)ComboOrigem.ItemsSource)
            .FirstOrDefault(c => c.Id == Database.CarteiraBancoId);
        ComboDestino.SelectedItem = ((List<Carteira>)ComboDestino.ItemsSource)
            .FirstOrDefault(c => c.Id == Database.CarteiraDinheiroFisicoId);
        CampoData.SelectedDate = DateTime.Today;
    }

    private void ValidarDigitoValor(object? sender, TextInputEventArgs e) => MascaraValor.ValidarDigito(sender, e);

    private void FormatarAoSair(object? sender, FocusChangedEventArgs e) => MascaraValor.FormatarAoSair(sender, e);

    private void Salvar(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null)
        {
            return;
        }

        MostrarErro(null);
        try
        {
            var origem = ComboOrigem.SelectedItem as Carteira;
            var destino = ComboDestino.SelectedItem as Carteira;

            if (origem is null || destino is null)
            {
                MostrarErro("Selecione as carteiras de origem e destino");
                return;
            }

            if (CampoData.SelectedDate is null)
            {
                MostrarErro("Selecione uma data");
                return;
            }

            _servicos.Carteiras.Transferir(
                origem.Id,
                destino.Id,
                ValorMonetario.ParseCentavos(CampoValor.Text ?? ""),
                DateOnly.FromDateTime(CampoData.SelectedDate.Value.DateTime),
                CampoComentario.Text ?? "");

            Close(true);
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
        }
    }

    private void Cancelar(object? sender, RoutedEventArgs e) => Close(false);

    private void MostrarErro(string? mensagem)
    {
        if (mensagem is null)
        {
            TxtErro.IsVisible = false;
            TxtErro.Text = "";
        }
        else
        {
            TxtErro.Text = mensagem;
            TxtErro.IsVisible = true;
        }
    }
}
