using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia.Dialogos;

public partial class CartaoDialog : Window
{
    private readonly Servicos? _servicos;
    private CompraCartaoCredito? _emEdicao;

    public CartaoDialog()
    {
        InitializeComponent();
    }

    public CartaoDialog(Servicos servicos) : this()
    {
        _servicos = servicos;
        Icone.Source = Icones.CarregarDeDialogo("credito.png");
    }

    public void Configurar(CompraCartaoCredito? compra)
    {
        if (_servicos is null)
        {
            return;
        }

        _emEdicao = compra;
        ComboCarteira.ItemsSource = _servicos.Carteiras.ListarCarteiras();

        if (compra is null)
        {
            CampoVencimento.DataSelecionada = DateTime.Today.AddMonths(1);
            CampoPagas.Text = "0";
            CampoEntrada.Text = "0";
            PainelPagamento.IsVisible = false; // só faz sentido em compra existente
            ComboCarteira.SelectedItem = ((List<Carteira>)ComboCarteira.ItemsSource).FirstOrDefault();
            return;
        }

        TxtTitulo.Text = "Detalhes da compra";
        Title = "Detalhes da compra";
        CampoNome.Text = compra.Nome;
        CampoValor.Text = (compra.ValorTotalCentavos / 100m).ToString("N2", Formatacao.CulturaBr);
        CampoEntrada.Text = (compra.ValorEntradaCentavos / 100m).ToString("N2", Formatacao.CulturaBr);
        CampoParcelas.Text = compra.Parcelas.ToString();
        CampoPagas.Text = compra.ParcelasPagas.ToString();
        CampoVencimento.DataSelecionada = compra.Vencimento.ToDateTime(TimeOnly.MinValue);
        ComboCarteira.SelectedItem = ((List<Carteira>)ComboCarteira.ItemsSource)
            .FirstOrDefault(c => c.Id == (compra.CarteiraId ?? Database.CarteiraBancoId));
        BotaoSalvar.Content = "Atualizar";
        BotaoExcluir.IsVisible = true;

        bool legado = compra.TransacaoId is not null;
        TxtAvisoLegado.IsVisible = legado;
        TxtNota.IsVisible = !legado;
        PainelPagamento.IsVisible = !legado && compra.ParcelasRestantes > 0;
        CampoEntrada.IsEnabled = !legado;

        if (PainelPagamento.IsVisible)
        {
            // última parcela restante usa o valor exato (absorve o resíduo de arredondamento)
            CampoValorPagamento.Text =
                (compra.ValorParcelaAtualCentavos / 100m).ToString("N2", Formatacao.CulturaBr);
        }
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
            if (CampoVencimento.DataSelecionada is null)
            {
                MostrarErro("Selecione a data de vencimento");
                return;
            }

            if (!int.TryParse((CampoParcelas.Text ?? "").Trim(), out int parcelas))
            {
                MostrarErro("Informe o número de parcelas");
                return;
            }

            if (!int.TryParse((CampoPagas.Text ?? "").Trim(), out int pagas))
            {
                MostrarErro("Informe quantas parcelas já foram pagas (0 se nenhuma)");
                return;
            }

            var carteira = ComboCarteira.SelectedItem as Carteira;
            if (carteira is null)
            {
                MostrarErro("Selecione a carteira de onde sai o valor");
                return;
            }

            _servicos.Cartao.Salvar(
                _emEdicao?.Id,
                CampoNome.Text ?? "",
                ValorMonetario.ParseCentavos(CampoValor.Text ?? ""),
                parcelas,
                pagas,
                DateOnly.FromDateTime(CampoVencimento.DataSelecionada.Value),
                carteira.Id,
                ValorMonetario.ParseCentavos(string.IsNullOrWhiteSpace(CampoEntrada.Text) ? "0" : CampoEntrada.Text));

            Close(true);
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
        }
    }

    /// <summary>Paga a próxima parcela com o valor informado (amortização incluída).</summary>
    private void PagarParcela(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null || _emEdicao is null)
        {
            return;
        }

        MostrarErro(null);
        try
        {
            long valor = ValorMonetario.ParseCentavos(CampoValorPagamento.Text ?? "");
            _servicos.Cartao.PagarProximaParcela(_emEdicao.Id, valor);

            // recarrega o estado para refletir a parcela paga (permite amortizar em sequência)
            Configurar(_servicos.Cartao.BuscarPorId(_emEdicao.Id));
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
        }
    }

    private async void Excluir(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null || _emEdicao is null)
        {
            return;
        }

        var resposta = await DialogoMensagem.MostrarAsync(this,
            "Tem certeza que deseja excluir esta compra? Pagamentos registrados (entrada e parcelas) serão estornados.",
            "Excluir compra", DialogoBotoes.SimNao);

        if (resposta != DialogoResultado.Sim)
        {
            return;
        }

        _servicos.Cartao.Deletar(_emEdicao.Id);
        Close(true);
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
