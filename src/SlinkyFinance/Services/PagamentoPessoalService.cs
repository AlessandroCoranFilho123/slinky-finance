using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Services;

/// <summary>
/// Compromissos recorrentes "A pagar" (Fase C, D-19) — dívidas que não passam
/// por banco/cartão: dividir streaming com amigos, contribuições, etc. O
/// rastreio é pela PRÓXIMA ocorrência: "Marcar como pago" gera (opcionalmente)
/// a saída na carteira escolhida e avança o vencimento em um mês. As transações
/// geradas são lançamentos reais do usuário: excluir o compromisso NÃO as
/// estorna (o dinheiro de fato saiu no passado).
/// </summary>
public sealed class PagamentoPessoalService(
    Database db,
    PagamentoPessoalRepository repository,
    TransacaoRepository transacaoRepository,
    CarteiraService carteiras)
{
    public void Salvar(Guid? id, string nome, long valorCentavos, DateOnly proximoVencimento, bool ativo, string comentario)
    {
        var pagamento = Validar(id, nome, valorCentavos, proximoVencimento, ativo, comentario);

        db.EmTransacao(() =>
        {
            if (id is null)
            {
                repository.Inserir(pagamento);
            }
            else
            {
                repository.Atualizar(pagamento);
            }
        });
    }

    /// <summary>Marca a ocorrência atual como paga: gera a saída (quando
    /// solicitado, validando saldo) e avança o vencimento em um mês.</summary>
    public void MarcarComoPago(Guid id, Guid carteiraId, bool registrarTransacao)
    {
        db.EmTransacao(() =>
        {
            var pagamento = repository.BuscarPorId(id)
                ?? throw new ArgumentException("Compromisso não encontrado");

            DateOnly hoje = DateOnly.FromDateTime(DateTime.Today);

            if (registrarTransacao)
            {
                if (pagamento.ValorCentavos > carteiras.CalcularSaldoCarteiraCentavos(carteiraId))
                {
                    throw new ArgumentException("Saldo insuficiente");
                }

                transacaoRepository.Inserir(new Transacao(
                    Guid.NewGuid(),
                    $"A pagar: {pagamento.Nome}",
                    pagamento.Comentario,
                    pagamento.ValorCentavos,
                    TipoTransacao.Saida,
                    hoje,
                    null,
                    Categoria.Outros,
                    carteiraId));
            }

            repository.Atualizar(pagamento with { ProximoVencimento = PagamentoPessoal.ProximoMes(pagamento.ProximoVencimento) });
        });
    }

    public void Deletar(Guid id)
    {
        db.EmTransacao(() => repository.Deletar(id));
    }

    public PagamentoPessoal? BuscarPorId(Guid id) => repository.BuscarPorId(id);

    public List<PagamentoPessoal> ListarTodas() => repository.ListarTodas();

    public List<PagamentoPessoal> ListarAtivas() => repository.ListarTodas().Where(p => p.Ativo).ToList();

    public long TotalMensalCentavos() => ListarAtivas().Sum(p => p.ValorCentavos);

    /// <summary>Compromissos ativos vencendo em até `dias` (inclui vencidos) —
    /// base do banner de próximos pagamentos e da contagem na tela.</summary>
    public List<PagamentoPessoal> VencendoEmAte(int dias, DateOnly hoje) => ListarAtivas()
        .Where(p => p.DiasAteVencimento(hoje) <= dias)
        .OrderBy(p => p.ProximoVencimento)
        .ToList();

    private static PagamentoPessoal Validar(Guid? id, string nome, long valorCentavos, DateOnly proximoVencimento, bool ativo, string comentario)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("Nome não pode estar vazio");
        }

        if (valorCentavos <= 0)
        {
            throw new ArgumentException("Valor deve ser positivo");
        }

        return new PagamentoPessoal(
            id ?? Guid.NewGuid(),
            nome.Trim(),
            valorCentavos,
            proximoVencimento,
            ativo,
            comentario?.Trim() ?? string.Empty);
    }
}
