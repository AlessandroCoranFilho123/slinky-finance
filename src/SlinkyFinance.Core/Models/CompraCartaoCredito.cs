namespace SlinkyFinance.Models;

public sealed record CompraCartaoCredito(
    Guid Id,
    string Nome,
    long ValorTotalCentavos,
    int Parcelas,
    DateOnly Vencimento,
    int ParcelasPagas = 0,
    Guid? CarteiraId = null,
    Guid? TransacaoId = null,
    long ValorEntradaCentavos = 0)
{
    /// <summary>Valor que realmente será financiado em parcelas (total menos entrada).</summary>
    public long ValorFinanciadoCentavos => ValorTotalCentavos - ValorEntradaCentavos;

    public long ValorParcelaCentavos => Parcelas <= 0 ? 0 : (long)Math.Round(ValorFinanciadoCentavos / (double)Parcelas, MidpointRounding.AwayFromZero);

    /// <summary>A última parcela absorve o resíduo de arredondamento das demais
    /// (Σ parcelas iguais raramente fecha com o financiado, ex.: 1.311,23 ÷ 16).</summary>
    public long ValorUltimaParcelaCentavos => Parcelas <= 0 ? 0 : ValorFinanciadoCentavos - (Parcelas - 1) * ValorParcelaCentavos;

    /// <summary>Valor da parcela que vence agora: a última, se só falta ela.</summary>
    public long ValorParcelaAtualCentavos => ParcelasRestantes == 1 ? ValorUltimaParcelaCentavos : ValorParcelaCentavos;

    /// <summary>Em aberto exato desta compra: (restantes − 1) × parcela + última
    /// — fecha com o valor financiado em qualquer ponto do contrato.</summary>
    public long TotalAbertoCentavos => ParcelasRestantes == 0
        ? 0
        : (ParcelasRestantes - 1) * ValorParcelaCentavos + ValorUltimaParcelaCentavos;

    /// <summary>Parcelas que ainda não foram pagas (D-11): base dos totais em aberto.</summary>
    public int ParcelasRestantes => Math.Max(0, Parcelas - Math.Max(0, ParcelasPagas));

    public long DiasAteVencimento(DateOnly hoje) => Vencimento.DayNumber - hoje.DayNumber;

    public StatusVencimento CalcularStatusVencimento(DateOnly hoje)
    {
        long dias = DiasAteVencimento(hoje);
        if (dias <= 0)
        {
            return StatusVencimento.Vermelho;
        }

        return dias <= 7 ? StatusVencimento.Laranja : StatusVencimento.Verde;
    }

    public string AvisoVencimento(DateOnly hoje)
    {
        long dias = DiasAteVencimento(hoje);
        if (dias < 0)
        {
            return $"Vencido há {Math.Abs(dias)} dia(s)";
        }

        if (dias == 0)
        {
            return "Vence hoje";
        }

        return dias <= 7 ? $"Vence em {dias} dia(s)" : "";
    }
}

/// <summary>D-30: <c>GerarMovimentacao = false</c> torna o registro uma anotação
/// pura — nenhuma saída/entrada é lançada na carteira (<c>TransacaoId</c> fica
/// nulo) e o empréstimo serve só para rastreio/lembrete da dívida. Caso de uso:
/// o dinheiro já saiu por outra transação (ex.: divisão de uma compra já lançada).</summary>
public sealed record Emprestimo(
    Guid Id,
    TipoEmprestimo Tipo,
    string Nome,
    long ValorCentavos,
    DateOnly DataPagamento,
    Guid? CarteiraId = null,
    Guid? TransacaoId = null,
    bool GerarMovimentacao = true);

/// <summary>Pagamento vinculado a uma compra no cartão (D-14): a entrada paga no
/// ato do acordo e cada parcela quitada. Cada pagamento tem sua própria
/// movimentação na carteira (transacao_id) para estorno individual.</summary>
public sealed record PagamentoCartao(
    Guid Id,
    Guid CompraId,
    long ValorCentavos,
    DateOnly Data,
    Guid TransacaoId,
    TipoPagamentoCartao Tipo);

public enum TipoPagamentoCartao
{
    Entrada,
    Parcela
}
