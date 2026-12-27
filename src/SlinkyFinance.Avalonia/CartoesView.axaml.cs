using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class CartoesView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos;

    public CartoesView(Servicos servicos)
    {
        InitializeComponent();
        _servicos = servicos;
        Atualizar();
    }

    public void Atualizar()
    {
        TxtAberto.Text = Formatacao.Moeda(_servicos.Cartao.CalcularTotalAbertoCentavos());
        TxtParcelasMes.Text = Formatacao.Moeda(_servicos.Cartao.CalcularTotalParcelasMesCentavos());
        var hoje = DateOnly.FromDateTime(DateTime.Today); // SF-016: data calculada a cada atualização
        long vencendo = _servicos.Cartao.ContarVencendoEmAte(7, hoje);
        TxtVencendo.Text = $"{vencendo} compra(s)";

        var compras = _servicos.Cartao.ListarTodas()
            .Select(c => new LinhaCompra(c, hoje))
            .ToList();
        ListaCompras.ItemsSource = compras;
        EstadoVazio.IsVisible = compras.Count == 0;
    }

    private async void NovaCompra(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e) => await AbrirDialogo(null);

    private async void EditarCompra(object? sender, TappedEventArgs e)
    {
        if (InteracaoAvalonia.ItemSelecionado(ListaCompras, out LinhaCompra? linha) && linha is not null)
        {
            await AbrirDialogo(linha.Compra);
        }
    }

    private async Task AbrirDialogo(CompraCartaoCredito? compra)
    {
        var dialogo = new Dialogos.CartaoDialog(_servicos);
        dialogo.Configurar(compra);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }
}
