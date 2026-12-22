using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using SlinkyFinance.Data;
using SlinkyFinance.Services;
using SlinkyFinance.Views.Dialogs;

namespace SlinkyFinance.Views;

public partial class DashboardView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos = App.Servicos!;

    public DashboardView()
    {
        InitializeComponent();
        Atualizar();
    }

    public void Atualizar()
    {
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        var primeiroDia = new DateOnly(hoje.Year, hoje.Month, 1);

        TxtSaldo.Text = Formatacao.Moeda(_servicos.Carteiras.CalcularSaldoTotalCentavos());
        TxtReceitas.Text = Formatacao.Moeda(_servicos.Transacoes.CalcularReceitasMes(primeiroDia));
        TxtDespesas.Text = Formatacao.Moeda(_servicos.Transacoes.CalcularDespesasMes(primeiroDia));

        long saldoBanco = _servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId);
        long saldoDinheiro = _servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId);
        TxtSaldoBanco.Text = Formatacao.Moeda(saldoBanco);
        TxtSaldoDinheiro.Text = Formatacao.Moeda(saldoDinheiro);

        var nomesCarteiras = _servicos.Carteiras.ListarCarteiras()
            .ToDictionary(c => c.Id, c => c.Nome);

        ListaTransacoes.ItemsSource = _servicos.Transacoes.ListarRecentes(10)
            .Select(t => new LinhaTransacao(t, nomesCarteiras.GetValueOrDefault(t.CarteiraId ?? Database.CarteiraBancoId, "")))
            .ToList();

        ListaMetas.ItemsSource = _servicos.Metas.ListarTodasMetas()
            .Select(m => new LinhaMeta(m))
            .ToList();

        AtualizarVencimentos(hoje);
    }

    /// <summary>Banner "Próximos pagamentos" (Fase C/D-19): compras do cartão e
    /// compromissos "A pagar" vencendo em até 7 dias (vencidos incluídos),
    /// ordenados pelo mais urgente. Some quando não há nada.</summary>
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
        CardVencimentos.Visibility = itens.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private static System.Windows.Media.Brush CorDeStatus(Models.StatusVencimento status) => Icones.BrushDeRecurso(status switch
    {
        Models.StatusVencimento.Vermelho => "BrushSaida",
        Models.StatusVencimento.Laranja => "BrushAviso",
        _ => "BrushEntrada"
    });

    private void NovaTransacao(object sender, RoutedEventArgs e) => AbrirDialogTransacao(null);

    private void EditarTransacao(object sender, MouseButtonEventArgs e)
    {
        if (InteracaoLista.ItemSobCursor<LinhaTransacao>(e, out var linha))
        {
            AbrirDialogTransacao(linha.Transacao);
        }
    }

    private void AoTeclarLista(object sender, KeyEventArgs e)
    {
        if (InteracaoLista.EnterNoSelecionado<LinhaTransacao>(e, ListaTransacoes.SelectedItem, out var linha))
        {
            AbrirDialogTransacao(linha.Transacao);
        }
    }

    private void AbrirDialogTransacao(Models.Transacao? transacao)
    {
        var dialogo = new TransacaoDialog { Owner = Window.GetWindow(this) };
        dialogo.Configurar(transacao);
        if (dialogo.ShowDialog() == true)
        {
            Atualizar();
        }
    }

    private void NovaMeta(object sender, RoutedEventArgs e) => AbrirDialogMeta(null);

    private void EditarMeta(object sender, MouseButtonEventArgs e)
    {
        if (InteracaoLista.ItemSobCursor<LinhaMeta>(e, out var linha))
        {
            AbrirDialogMeta(linha.Meta);
        }
    }

    private void AoTeclarListaMeta(object sender, KeyEventArgs e)
    {
        if (InteracaoLista.EnterNoSelecionado<LinhaMeta>(e, ListaMetas.SelectedItem, out var linha))
        {
            AbrirDialogMeta(linha.Meta);
        }
    }

    private void AbrirDialogMeta(Models.Meta? meta)
    {
        var dialogo = new MetaDialog { Owner = Window.GetWindow(this) };
        dialogo.Configurar(meta);
        if (dialogo.ShowDialog() == true)
        {
            Atualizar();
        }
    }

    private void AbrirCarteiras(object sender, RoutedEventArgs e)
    {
        var dialogo = new CarteirasDialog { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true)
        {
            Atualizar();
        }
    }

    private void AbrirTransferencia(object sender, RoutedEventArgs e)
    {
        var dialogo = new TransferenciaDialog { Owner = Window.GetWindow(this) };
        if (dialogo.ShowDialog() == true)
        {
            Atualizar();
        }
    }

    private void IrParaTransacoes(object sender, RoutedEventArgs e)
    {
        var janela = (MainWindow)Window.GetWindow(this)!;
        janela.NavTransacoes.IsChecked = true; // Checked → navega para Transações
    }
}
