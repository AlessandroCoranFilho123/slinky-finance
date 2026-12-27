using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia.Dialogos;

public partial class EmprestimoDialog : Window
{
    private readonly Servicos? _servicos;
    private Emprestimo? _emEdicao;

    public EmprestimoDialog()
    {
        InitializeComponent();
    }

    public EmprestimoDialog(Servicos servicos) : this()
    {
        _servicos = servicos;
        Icone.Source = Icones.CarregarDeDialogo("emprestimo.png");
        CampoData.DataSelecionada = DateTime.Today;
    }

    public void Configurar(Emprestimo? emprestimo)
    {
        if (_servicos is null)
        {
            return;
        }

        _emEdicao = emprestimo;
        ComboCarteira.ItemsSource = _servicos.Carteiras.ListarCarteiras();

        if (emprestimo is null)
        {
            BotaoEmprestei.IsChecked = true;
            ComboCarteira.SelectedItem = ((List<Carteira>)ComboCarteira.ItemsSource).FirstOrDefault();
            AplicarEstadoSomenteAnotacao();
            return;
        }

        TxtTitulo.Text = "Detalhes do empréstimo";
        Title = "Detalhes do empréstimo";
        CampoNome.Text = emprestimo.Nome;
        CampoValor.Text = (emprestimo.ValorCentavos / 100m).ToString("N2", Formatacao.CulturaBr);
        CampoData.DataSelecionada = emprestimo.DataPagamento.ToDateTime(TimeOnly.MinValue);
        ComboCarteira.SelectedItem = ((List<Carteira>)ComboCarteira.ItemsSource)
            .FirstOrDefault(c => c.Id == (emprestimo.CarteiraId ?? Database.CarteiraBancoId));
        BotaoSalvar.Content = "Atualizar";
        BotaoExcluir.IsVisible = true;
        BotaoEmprestei.IsChecked = emprestimo.Tipo == TipoEmprestimo.Emprestei;
        BotaoPedi.IsChecked = emprestimo.Tipo == TipoEmprestimo.PediEmprestado;
        CheckSomenteAnotacao.IsChecked = !emprestimo.GerarMovimentacao;
        AplicarEstadoSomenteAnotacao();
    }

    private void AoMudarSomenteAnotacao(object? sender, RoutedEventArgs e) => AplicarEstadoSomenteAnotacao();

    /// <summary>D-30: no modo "somente anotação" a carteira não se aplica —
    /// o combo é desabilitado e a explicação padrão dá lugar à da anotação.</summary>
    private void AplicarEstadoSomenteAnotacao()
    {
        bool somenteAnotacao = CheckSomenteAnotacao.IsChecked == true;
        ComboCarteira.IsEnabled = !somenteAnotacao;
        TxtAjuda.IsVisible = !somenteAnotacao;
        TxtAjudaAnotacao.IsVisible = somenteAnotacao;
    }

    private TipoEmprestimo TipoAtual => BotaoEmprestei.IsChecked == true
        ? TipoEmprestimo.Emprestei
        : TipoEmprestimo.PediEmprestado;

    private void AoMudarTipo(object? sender, RoutedEventArgs e)
    {
        // Garante sempre exatamente um tipo marcado (SF-003).
        if (BotaoEmprestei.IsChecked != true && BotaoPedi.IsChecked != true)
        {
            (sender as ToggleButton ?? BotaoEmprestei).IsChecked = true;
            return;
        }

        if (BotaoEmprestei.IsChecked == true && BotaoPedi.IsChecked == true)
        {
            if (sender == BotaoEmprestei)
            {
                BotaoPedi.IsChecked = false;
            }
            else
            {
                BotaoEmprestei.IsChecked = false;
            }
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
            if (CampoData.DataSelecionada is null)
            {
                MostrarErro("Selecione a data de pagamento");
                return;
            }

            var carteira = ComboCarteira.SelectedItem as Carteira;
            bool somenteAnotacao = CheckSomenteAnotacao.IsChecked == true;
            if (carteira is null && !somenteAnotacao)
            {
                MostrarErro("Selecione a carteira da movimentação");
                return;
            }

            _servicos.Emprestimos.Salvar(
                _emEdicao?.Id,
                TipoAtual,
                CampoNome.Text ?? "",
                ValorMonetario.ParseCentavos(CampoValor.Text ?? ""),
                DateOnly.FromDateTime(CampoData.DataSelecionada.Value),
                carteira?.Id,
                !somenteAnotacao);

            Close(true);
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
            "Tem certeza que deseja excluir este empréstimo?",
            "Excluir empréstimo", DialogoBotoes.SimNao);

        if (resposta != DialogoResultado.Sim)
        {
            return;
        }

        _servicos.Emprestimos.Deletar(_emEdicao.Id);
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
