using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class APagarView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos;

    public APagarView(Servicos servicos)
    {
        InitializeComponent();
        _servicos = servicos;
        Atualizar();
    }

    public void Atualizar()
    {
        TxtTotalMensal.Text = Formatacao.Moeda(_servicos.PagamentosPessoais.TotalMensalCentavos());
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        long vencendo = _servicos.PagamentosPessoais.VencendoEmAte(7, hoje).Count;
        TxtVencendo.Text = $"{vencendo} compromisso(s)";

        var pagamentos = _servicos.PagamentosPessoais.ListarTodas()
            .Select(p => new LinhaPagamentoPessoal(p, hoje))
            .ToList();
        ListaPagamentos.ItemsSource = pagamentos;
        EstadoVazio.IsVisible = pagamentos.Count == 0;
    }

    private async void NovoPagamento(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e) => await AbrirDialogo(null);

    private async void EditarPagamento(object? sender, TappedEventArgs e)
    {
        if (InteracaoAvalonia.ItemSelecionado(ListaPagamentos, out LinhaPagamentoPessoal? linha) && linha is not null)
        {
            await AbrirDialogo(linha.Pagamento);
        }
    }

    private async Task AbrirDialogo(PagamentoPessoal? pagamento)
    {
        var dialogo = new Dialogos.PagamentoPessoalDialog(_servicos);
        dialogo.Configurar(pagamento);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }
}
