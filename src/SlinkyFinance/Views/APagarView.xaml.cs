using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SlinkyFinance.Services;
using SlinkyFinance.Views.Dialogs;

namespace SlinkyFinance.Views;

public partial class APagarView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos = App.Servicos!;

    public APagarView()
    {
        InitializeComponent();
        Atualizar();
    }

    public void Atualizar()
    {
        TxtTotalMensal.Text = Formatacao.Moeda(_servicos.PagamentosPessoais.TotalMensalCentavos());
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        long vencendo = _servicos.PagamentosPessoais.VencendoEmAte(7, hoje).Count;
        TxtVencendo.Text = $"{vencendo} compromisso(s)";

        ListaPagamentos.ItemsSource = _servicos.PagamentosPessoais.ListarTodas()
            .Select(p => new LinhaPagamentoPessoal(p, hoje))
            .ToList();
    }

    private void NovoPagamento(object sender, RoutedEventArgs e) => AbrirDialogo(null);

    private void EditarPagamento(object sender, MouseButtonEventArgs e)
    {
        if (InteracaoLista.ItemSobCursor<LinhaPagamentoPessoal>(e, out var linha))
        {
            AbrirDialogo(linha.Pagamento);
        }
    }

    private void AoTeclarLista(object sender, KeyEventArgs e)
    {
        if (InteracaoLista.EnterNoSelecionado<LinhaPagamentoPessoal>(e, ListaPagamentos.SelectedItem, out var linha))
        {
            AbrirDialogo(linha.Pagamento);
        }
    }

    private void AbrirDialogo(Models.PagamentoPessoal? pagamento)
    {
        var dialogo = new PagamentoPessoalDialog { Owner = Window.GetWindow(this) };
        dialogo.Configurar(pagamento);
        if (dialogo.ShowDialog() == true)
        {
            Atualizar();
        }
    }
}
