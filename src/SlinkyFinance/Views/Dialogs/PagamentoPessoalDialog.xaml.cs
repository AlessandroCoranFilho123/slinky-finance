using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Views.Dialogs;

public partial class PagamentoPessoalDialog : Window
{
    private readonly Servicos _servicos = App.Servicos!;
    private PagamentoPessoal? _emEdicao;

    public PagamentoPessoalDialog()
    {
        InitializeComponent();
        Icone.Source = Icones.CarregarDeDialogo("categoria/saida.png");
        JanelaNativa.AoFonteInicializada(this);
    }

    public void Configurar(PagamentoPessoal? pagamento)
    {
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
        BotaoExcluir.Visibility = Visibility.Visible;
        PainelPagar.Visibility = pagamento.Ativo ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ValidarDigitoValor(object sender, TextCompositionEventArgs e) => MascaraValor.ValidarDigitos(sender, e);

    private void FormatarAoSair(object sender, RoutedEventArgs e) => MascaraValor.FormatarAoSair((System.Windows.Controls.TextBox)sender);

    private void Salvar(object sender, RoutedEventArgs e)
    {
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
                CampoNome.Text,
                ValorMonetario.ParseCentavos(CampoValor.Text),
                DateOnly.FromDateTime(CampoVencimento.DataSelecionada.Value),
                CheckAtivo.IsChecked == true,
                CampoComentario.Text);

            DialogResult = true;
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
        }
    }

    private void Pagar(object sender, RoutedEventArgs e)
    {
        MostrarErro(null);
        if (_emEdicao is null)
        {
            return;
        }

        try
        {
            var carteira = (Carteira?)ComboCarteira.SelectedItem;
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

    private void Excluir(object sender, RoutedEventArgs e)
    {
        if (_emEdicao is null)
        {
            return;
        }

        var resposta = MessageBox.Show(this,
            "Tem certeza que deseja excluir este compromisso? As transações dos meses já pagos permanecem (foram pagas de fato).",
            "Excluir compromisso", MessageBoxButton.YesNo, MessageBoxImage.Question);

        if (resposta != MessageBoxResult.Yes)
        {
            return;
        }

        _servicos.PagamentosPessoais.Deletar(_emEdicao.Id);
        DialogResult = true;
    }

    private void Cancelar(object sender, RoutedEventArgs e) => DialogResult = false;

    private void MostrarErro(string? mensagem)
    {
        if (mensagem is null)
        {
            TxtErro.Visibility = Visibility.Collapsed;
            TxtErro.Text = "";
        }
        else
        {
            TxtErro.Text = mensagem;
            TxtErro.Visibility = Visibility.Visible;
        }
    }
}
