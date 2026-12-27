using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Data;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia.Dialogos;

public partial class CarteirasDialog : Window
{
    private readonly Servicos? _servicos;

    public CarteirasDialog()
    {
        InitializeComponent();
    }

    public CarteirasDialog(Servicos servicos) : this()
    {
        _servicos = servicos;
        CarregarValores();
    }

    private void CarregarValores()
    {
        if (_servicos is null)
        {
            return;
        }

        var banco = _servicos.Carteiras.BuscarPorId(Database.CarteiraBancoId);
        var dinheiro = _servicos.Carteiras.BuscarPorId(Database.CarteiraDinheiroFisicoId);
        CampoBanco.Text = ((banco?.SaldoInicialCentavos ?? 0) / 100m).ToString("N2", Formatacao.CulturaBr);
        CampoDinheiro.Text = ((dinheiro?.SaldoInicialCentavos ?? 0) / 100m).ToString("N2", Formatacao.CulturaBr);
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
            // Uma única transação: se a segunda carteira falhar, a primeira não fica aplicada.
            _servicos.Db.EmTransacao(() =>
            {
                _servicos.Carteiras.AtualizarSaldoInicial(
                    Database.CarteiraBancoId, ValorMonetario.ParseCentavos(CampoBanco.Text ?? ""));
                _servicos.Carteiras.AtualizarSaldoInicial(
                    Database.CarteiraDinheiroFisicoId, ValorMonetario.ParseCentavos(CampoDinheiro.Text ?? ""));
            });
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
