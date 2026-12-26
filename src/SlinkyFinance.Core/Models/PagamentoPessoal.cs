namespace SlinkyFinance.Models;

/// <summary>Compromisso recorrente de pagamento que não passa por banco/cartão
/// (Fase C, D-19): ex. dividir streaming com amigos e enviar o pix todo mês.
/// O rastreio é pela próxima ocorrência: ao marcar como pago, o vencimento
/// avança um mês — sem tabela de histórico (o histórico real fica nas
/// transações geradas, que não pertencem ao compromisso).</summary>
public sealed record PagamentoPessoal(
    Guid Id,
    string Nome,
    long ValorCentavos,
    DateOnly ProximoVencimento,
    bool Ativo = true,
    string Comentario = "")
{
    public long DiasAteVencimento(DateOnly hoje) => ProximoVencimento.DayNumber - hoje.DayNumber;

    /// <summary>Próxima ocorrência mensal após a data informada (mesmo dia).</summary>
    public static DateOnly ProximoMes(DateOnly vencimento) =>
        vencimento.AddMonths(1);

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
