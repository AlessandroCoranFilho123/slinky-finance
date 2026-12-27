using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia.Dialogos;

public partial class PagamentoPessoalDialog : Window
{
    private readonly Servicos? _servicos;
    private PagamentoPessoal? _emEdicao;

    public PagamentoPessoalDialog()
    {
        InitializeComponent();
    }

    public PagamentoPessoalDialog(Servicos servicos) : this()
    {
        _servicos = servicos;
        Icone.Source = Icones.CarregarDeDialogo("categoria/saida.png");
    }

    public void Configurar(PagamentoPessoal? pagamento)
    {
        if (_servicos is null)
        {
            return;
        }

        _emEdicao = pagamento;

        ComboCarteira.ItemsSource = _servicos.Carteiras.ListarCarteiras();
        ComboCarteira.SelectedItem = ((List<Carteira>)ComboCarteira.ItemsSource).FirstOrDefault();

        if (pagamento is null)
        {
            CampoVencimento.DataSelecionada = DateTime.Today.AddMonths(1);
            CheckAtivo.IsChecked = true;
            CheckRegistrar.IsChecked = true;
            return;
        }

        TxtTitulo.Text = "Detalhes do compromisso";
        Title = "Detalhes do compromisso";
        CampoNome.Text = pagamento.Nome;
        CampoValor.Text = (pagamento.ValorCentavos / 100m).ToString("N2", Formatacao.CulturaBr);
        CampoVencimento.DataSelecionada = pagamento.ProximoVencimento.ToDateTime(TimeOnly.MinValue);
        CampoComentario.Text = pagamento.Comentario;
        CheckAtivo.IsChecked = pagamento.Ativo;
        BotaoSalvar.Content = "Atualizar";
        BotaoExcluir.IsVisible = true;
        PainelPagar.IsVisible = pagamento.Ativo;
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
                MostrarErro("Selecione a data do próximo vencimento");
                return;
            }

            _servicos.PagamentosPessoais.Salvar(
                _emEdicao?.Id,
                CampoNome.Text ?? "",
                ValorMonetario.ParseCentavos(CampoValor.Text ?? ""),
                DateOnly.FromDateTime(CampoVencimento.DataSelecionada.Value),
                CheckAtivo.IsChecked == true,
                CampoComentario.Text ?? "");

            Close(true);
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
        }
    }

    private void Pagar(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null || _emEdicao is null)
        {
            return;
        }

        MostrarErro(null);
        try
        {
            var carteira = ComboCarteira.SelectedItem as Carteira;
            if (CheckRegistrar.IsChecked == true && carteira is null)
            {
                MostrarErro("Selecione a carteira de onde sai o valor");
                return;
            }

            _servicos.PagamentosPessoais.MarcarComoPago(
                _emEdicao.Id,
                carteira?.Id ?? Database.CarteiraBancoId,
                CheckRegistrar.IsChecked == true);

            // recarrega: o vencimento avançou um mês
            Configurar(_servicos.PagamentosPessoais.BuscarPorId(_emEdicao.Id));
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
            "Tem certeza que deseja excluir este compromisso? As transações dos meses já pagos permanecem (foram pagas de fato).",
            "Excluir compromisso", DialogoBotoes.SimNao);

        if (resposta != DialogoResultado.Sim)
        {
            return;
        }

        _servicos.PagamentosPessoais.Deletar(_emEdicao.Id);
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
