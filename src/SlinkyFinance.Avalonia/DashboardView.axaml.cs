using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class DashboardView : UserControl
{
    private readonly Servicos? _servicos;

    public DashboardView()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public DashboardView(Servicos servicos) : this()
    {
        _servicos = servicos;
        Atualizar();
    }

    private void Atualizar()
    {
        if (_servicos is null)
        {
            return;
        }

        var servicos = _servicos;
        var hoje = DateOnly.FromDateTime(DateTime.Today);
        var primeiroDia = new DateOnly(hoje.Year, hoje.Month, 1);

        TxtSaldo.Text = Formatacao.Moeda(servicos.Carteiras.CalcularSaldoTotalCentavos());
        TxtReceitas.Text = Formatacao.Moeda(servicos.Transacoes.CalcularReceitasMes(primeiroDia));
        TxtDespesas.Text = Formatacao.Moeda(servicos.Transacoes.CalcularDespesasMes(primeiroDia));

        TxtSaldoBanco.Text = Formatacao.Moeda(
            servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        TxtSaldoDinheiro.Text = Formatacao.Moeda(
            servicos.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));

        var nomesCarteiras = servicos.Carteiras.ListarCarteiras()
            .ToDictionary(c => c.Id, c => c.Nome);

        ListaTransacoes.ItemsSource = servicos.Transacoes.ListarRecentes(10)
            .Select(t => new DashboardTransacao(
                t.Descricao,
                $"{t.Data:dd/MM/yyyy} · {t.Categoria?.ToString() ?? "Sem categoria"}",
                Formatacao.Moeda(t.ValorCentavos),
                t.Tipo == TipoTransacao.Entrada,
                t.Tipo == TipoTransacao.Saida))
            .ToList();

        ListaMetas.ItemsSource = servicos.Metas.ListarTodasMetas()
            .Select(m => new DashboardMeta(
                m.Nome,
                m.SemAlvo
                    ? Formatacao.Moeda(m.AtualCentavos)
                    : $"{Formatacao.Moeda(m.AtualCentavos)} de {Formatacao.Moeda(m.AlvoCentavos!.Value)}",
                m.Progresso,
                $"{m.Progresso:P0}"))
            .ToList();

        var vencimentos = CriarVencimentos(servicos, hoje);
        ListaVencimentos.ItemsSource = vencimentos;
        CardVencimentos.IsVisible = vencimentos.Count > 0;
    }

    private static List<DashboardVencimento> CriarVencimentos(Servicos servicos, DateOnly hoje)
    {
        var itens = new List<DashboardVencimento>();

        foreach (var compra in servicos.Cartao.ListarTodas()
                     .Where(c => c.ParcelasRestantes > 0 && c.DiasAteVencimento(hoje) <= 7)
                     .OrderBy(c => c.Vencimento))
        {
            itens.Add(new DashboardVencimento(
                $"Cartão · {compra.Nome}",
                compra.AvisoVencimento(hoje),
                Formatacao.Moeda(compra.ValorParcelaAtualCentavos)));
        }

        foreach (var pagamento in servicos.PagamentosPessoais.VencendoEmAte(7, hoje))
        {
            itens.Add(new DashboardVencimento(
                $"A pagar · {pagamento.Nome}",
                pagamento.AvisoVencimento(hoje),
                Formatacao.Moeda(pagamento.ValorCentavos)));
        }

        return itens;
    }

    public sealed record DashboardTransacao(
        string Titulo,
        string Subtitulo,
        string Valor,
        bool IsEntrada,
        bool IsSaida);

    public sealed record DashboardMeta(
        string Nome,
        string TextoValores,
        double Progresso,
        string Percentual);

    public sealed record DashboardVencimento(
        string Titulo,
        string Aviso,
        string Valor);
}
