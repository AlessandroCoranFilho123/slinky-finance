using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class DashboardView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos;

    public DashboardView(Servicos servicos)
    {
        InitializeComponent();
        _servicos = servicos;
        Atualizar();
    }

    public void Atualizar()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        var primeiroDia = new DateOnly(hoje.Year, hoje.Month, 1);

        TxtSaldo.Text = Formatacao.Moeda(_servicos.Carteiras.CalcularSaldoTotalCentavos());
        TxtReceitas.Text = Formatacao.Moeda(_servicos.Transacoes.CalcularReceitasMes(primeiroDia));
        TxtDespesas.Text = Formatacao.Moeda(_servicos.Transacoes.CalcularDespesasMes(primeiroDia));

        TxtSaldoBanco.Text = Formatacao.Moeda(
            _servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        TxtSaldoDinheiro.Text = Formatacao.Moeda(
            _servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));

        var nomesCarteiras = _servicos.Carteiras.ListarCarteiras()
            .ToDictionary(c => c.Id, c => c.Nome);

        var transacoes = _servicos.Transacoes.ListarRecentes(10)
            .Select(t => new LinhaTransacao(
                t, nomesCarteiras.GetValueOrDefault(t.CarteiraId ?? Database.CarteiraBancoId, "")))
            .ToList();

        var metas = _servicos.Metas.ListarTodasMetas()
            .Select(m => new LinhaMeta(m))
            .ToList();
        ListaTransacoes.ItemsSource = transacoes;
        ListaMetas.ItemsSource = metas;
        EstadoTransacoes.IsVisible = transacoes.Count == 0;
        EstadoMetas.IsVisible = metas.Count == 0;

        AtualizarVencimentos(hoje);
    }

    /// <summary>Banner "Próximos pagamentos" (Fase C/D-19): compras do cartão e compromissos
    /// "A pagar" vencendo em até 7 dias (vencidos incluídos), ordenados pelo mais urgente.
    /// Some quando não há nada.</summary>
    private void AtualizarVencimentos(DateOnly hoje)
    {
        var itens = new List<LinhaVencimento>();

        foreach (var compra in _servicos.Cartao.ListarTodas()
                     .Where(c => c.ParcelasRestantes > 0 && c.DiasAteVencimento(hoje) <= 7)
                     .OrderBy(c => c.Vencimento))
        {
            itens.Add(new LinhaVencimento(
                $"Cartão · {compra.Nome}",
                compra.AvisoVencimento(hoje),
                Formatacao.Moeda(compra.ValorParcelaAtualCentavos),
                CorDeStatus(compra.CalcularStatusVencimento(hoje))));
        }

        foreach (var pagamento in _servicos.PagamentosPessoais.VencendoEmAte(7, hoje))
        {
            itens.Add(new LinhaVencimento(
                $"A pagar · {pagamento.Nome}",
                pagamento.AvisoVencimento(hoje),
                Formatacao.Moeda(pagamento.ValorCentavos),
                CorDeStatus(pagamento.CalcularStatusVencimento(hoje))));
        }

        ListaVencimentos.ItemsSource = itens;
        CardVencimentos.IsVisible = itens.Count > 0;
    }

    private static IBrush CorDeStatus(StatusVencimento status) => Icones.BrushDeRecurso(status switch
    {
        StatusVencimento.Vermelho => "BrushSaida",
        StatusVencimento.Laranja => "BrushAviso",
        _ => "BrushEntrada"
    });

    private async void NovaTransacao(object? sender, RoutedEventArgs e) => await AbrirDialogTransacao(null);

    private async void EditarTransacao(object? sender, TappedEventArgs e)
    {
        if (InteracaoAvalonia.ItemSelecionado(ListaTransacoes, out LinhaTransacao? linha) && linha is not null)
        {
            await AbrirDialogTransacao(linha.Transacao);
        }
    }

    private async Task AbrirDialogTransacao(Transacao? transacao)
    {
        var dialogo = new Dialogos.TransacaoDialog(_servicos);
        dialogo.Configurar(transacao);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }

    private async void NovaMeta(object? sender, RoutedEventArgs e) => await AbrirDialogMeta(null);

    private async void EditarMeta(object? sender, TappedEventArgs e)
    {
        if (InteracaoAvalonia.ItemSelecionado(ListaMetas, out LinhaMeta? linha) && linha is not null)
        {
            await AbrirDialogMeta(linha.Meta);
        }
    }

    private async Task AbrirDialogMeta(Meta? meta)
    {
        var dialogo = new Dialogos.MetaDialog(_servicos);
        dialogo.Configurar(meta);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }

    private async void AbrirCarteiras(object? sender, RoutedEventArgs e)
    {
        var dialogo = new Dialogos.CarteirasDialog(_servicos);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }

    private async void AbrirTransferencia(object? sender, RoutedEventArgs e)
    {
        var dialogo = new Dialogos.TransferenciaDialog(_servicos);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }

    private void IrParaTransacoes(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is MainWindow janela)
        {
            janela.NavegarPara("Transações");
        }
    }
}
