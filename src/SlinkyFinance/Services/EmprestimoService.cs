using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Services;

/// <summary>
/// Empréstimos (D-10): o cadastro gera a movimentação real na carteira —
/// "Emprestei" é saída, "Pedi emprestado" é entrada — vinculada via transacao_id;
/// exclusão estorna e edição reajusta. D-30: com
/// <c>gerarMovimentacao = false</c> o registro é uma anotação pura (sem saída/
/// entrada, transacao_id nulo) para dívidas cujo dinheiro já saiu por outra
/// transação — ex.: divisão de uma compra já lançada; a edição alterna o modo
/// (desligar estorna a movimentação, ligar gera uma nova).
/// </summary>
public sealed class EmprestimoService(
    Database db,
    EmprestimoRepository repository,
    TransacaoRepository transacaoRepository,
    TransacaoService transacoes)
{
    public void Salvar(Guid? id, TipoEmprestimo tipo, string nome, long valorCentavos, DateOnly dataPagamento, Guid? carteiraId, bool gerarMovimentacao = true)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("Nome não pode estar vazio");
        }

        if (valorCentavos <= 0)
        {
            throw new ArgumentException("Valor deve ser positivo");
        }

        if (id is not null && repository.BuscarPorId(id.Value) is null)
        {
            throw new ArgumentException("Empréstimo não encontrado");
        }

        var emprestimo = new Emprestimo(id ?? Guid.NewGuid(), tipo, nome.Trim(), valorCentavos, dataPagamento, carteiraId);

        db.EmTransacao(() =>
        {
            var hoje = DateOnly.FromDateTime(DateTime.Today);

            // D-13: edição preserva a competência da movimentação vinculada;
            // só a criação usa hoje.
            DateOnly dataMovimentacao = hoje;
            var movimentacaoAnterior = MovimentacaoAnterior(id);
            if (movimentacaoAnterior is not null)
            {
                dataMovimentacao = movimentacaoAnterior.Data;
            }

            EstornarMovimentacao(movimentacaoAnterior);

            // D-30: "somente anotação" não lança movimentação — o registro fica
            // só para rastreio/lembrete da dívida (transacao_id nulo).
            Transacao? movimentacao = null;
            if (gerarMovimentacao)
            {
                bool saida = tipo == TipoEmprestimo.Emprestei;
                movimentacao = new Transacao(
                    Guid.NewGuid(),
                    saida ? $"Empréstimo concedido: {emprestimo.Nome}" : $"Empréstimo recebido: {emprestimo.Nome}",
                    string.Empty,
                    emprestimo.ValorCentavos,
                    saida ? TipoTransacao.Saida : TipoTransacao.Entrada,
                    dataMovimentacao,
                    null,
                    Categoria.Emprestimo,
                    emprestimo.CarteiraId);

                transacaoRepository.Inserir(movimentacao);
            }

            if (id is null)
            {
                repository.Inserir(emprestimo with { TransacaoId = movimentacao?.Id, GerarMovimentacao = gerarMovimentacao });
            }
            else
            {
                repository.Atualizar(emprestimo with { TransacaoId = movimentacao?.Id, GerarMovimentacao = gerarMovimentacao });
            }
        });
    }

    public void Deletar(Guid id)
    {
        db.EmTransacao(() =>
        {
            EstornarMovimentacao(MovimentacaoAnterior(id));
            repository.Deletar(id);
        });
    }

    public List<Emprestimo> ListarTodas() => repository.ListarTodas();

    public List<Emprestimo> ListarPorTipo(TipoEmprestimo tipo) => repository.ListarPorTipo(tipo);

    public long TotalPorTipoCentavos(TipoEmprestimo tipo) => ListarPorTipo(tipo).Sum(e => e.ValorCentavos);

    private Transacao? MovimentacaoAnterior(Guid? id)
    {
        if (id is null)
        {
            return null;
        }

        var atual = repository.BuscarPorId(id.Value);
        return atual?.TransacaoId is null ? null : transacaoRepository.BuscarPorId(atual.TransacaoId.Value);
    }

    /// <summary>Exclui a movimentação vinculada via TransacaoService: reverte a
    /// meta quando a transação foi reclassificada (SF-006/D-05) e valida
    /// não-negatividade — o DELETE direto no repositório pulava essas regras
    /// (auditoria 15/11/2026).</summary>
    private void EstornarMovimentacao(Transacao? movimentacaoAnterior)
    {
        if (movimentacaoAnterior is not null)
        {
            transacoes.ExcluirTransacaoVinculada(movimentacaoAnterior.Id);
        }
    }
}
