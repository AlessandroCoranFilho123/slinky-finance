using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Services;

/// <summary>
/// Compras parceladas do cartão.
///
/// Modelo novo (D-14, revisão da D-10): no cadastro sai da carteira apenas a
/// ENTRADA (à vista). O valor financiado fica rastreado em "Em aberto" e sai da
/// carteira quando as parcelas são pagas — via "Pagar próxima parcela" (que
/// também cobre amortização: pagar a atual e a última com desconto informando o
/// valor efetivo), ou editando "Parcelas já pagas" (gera movimento da diferença).
/// Cada pagamento gera sua própria movimentação, vinculada em cartao_pagamento.
///
/// Registros legados (TransacaoId != null, criados na D-10): o valor total já
/// foi lançado no cadastro; a edição reajusta essa movimentação preservando a
/// competência (D-13) e a exclusão a estorna com a proteção de meta (SF-006).
/// Nada aqui altera registros legados além do que a D-10 já fazia.
/// </summary>
public sealed class CartaoCreditoService(
    Database db,
    CartaoCreditoRepository repository,
    PagamentoCartaoRepository pagamentos,
    TransacaoRepository transacaoRepository,
    TransacaoService transacoes,
    CarteiraService carteiras)
{
    public void Salvar(
        Guid? id,
        string nome,
        long valorTotalCentavos,
        int parcelas,
        int parcelasPagas,
        DateOnly vencimento,
        Guid? carteiraId,
        long valorEntradaCentavos = 0)
    {
        var compra = Validar(id, nome, valorTotalCentavos, valorEntradaCentavos, parcelas, parcelasPagas, vencimento, carteiraId);

        db.EmTransacao(() =>
        {
            if (id is null)
            {
                RegistrarCompra(compra);
                return;
            }

            AtualizarCompra(compra);
        });
    }

    /// <summary>Paga a próxima parcela em aberto com o valor informado (o padrão
    /// é o valor cheio da parcela; um valor menor registra o desconto de
    /// amortização, ex.: quitar a última parcela adiantada).</summary>
    public void PagarProximaParcela(Guid compraId, long valorPagoCentavos)
    {
        db.EmTransacao(() =>
        {
            var compra = repository.BuscarPorId(compraId)
                ?? throw new ArgumentException("Compra não encontrada");

            if (compra.TransacaoId is not null)
            {
                throw new ArgumentException(
                    "Compra de versão anterior: o valor total já foi lançado na carteira. Use o campo 'Parcelas já pagas' para registrar a quitação.");
            }

            if (compra.ParcelasRestantes <= 0)
            {
                throw new ArgumentException("Todas as parcelas já foram pagas");
            }

            RegistrarPagamento(compraId, valorPagoCentavos, TipoPagamentoCartao.Parcela,
                DateOnly.FromDateTime(DateTime.Today), $"Parcela: {compra.Nome}");

            repository.Atualizar(compra with { ParcelasPagas = compra.ParcelasPagas + 1 });
        });
    }

    public void Deletar(Guid id)
    {
        db.EmTransacao(() =>
        {
            var compra = repository.BuscarPorId(id);
            if (compra is not null)
            {
                if (compra.TransacaoId is not null)
                {
                    // D-10 legado: estorna a movimentação do valor total
                    // (proteção de meta SF-006 incluída via TransacaoService).
                    EstornarMovimentacao(MovimentacaoAnterior(compra));
                }

                // D-14: estorna entrada e parcelas pagas, devolvendo o dinheiro.
                // Pagamento primeiro, movimentação depois (FK RESTRICT em cartao_pagamento).
                foreach (var pagamento in pagamentos.ListarPorCompra(id))
                {
                    pagamentos.Deletar(pagamento.Id);
                    transacoes.ExcluirTransacaoVinculada(pagamento.TransacaoId);
                }
            }

            repository.Deletar(id);
        });
    }

    public CompraCartaoCredito? BuscarPorId(Guid id) => repository.BuscarPorId(id);

    public List<CompraCartaoCredito> ListarTodas() => repository.ListarTodas();

    public List<PagamentoCartao> ListarPagamentos(Guid compraId) => pagamentos.ListarPorCompra(compraId);

    public long CalcularTotalPagoCentavos(Guid compraId) => pagamentos.CalcularTotalPagoEmParcelas(compraId);

    /// <summary>Dívida restante com o cartão (D-06/D-11): soma do em aberto exato
    /// de cada compra — (restantes − 1) × parcela + última (absorve o resíduo).</summary>
    public long CalcularTotalAbertoCentavos() => ListarTodas().Sum(c => c.TotalAbertoCentavos);

    public long CalcularTotalParcelasMesCentavos() => ListarTodas()
        .Where(c => c.ParcelasRestantes > 0)
        .Sum(c => c.ValorParcelaAtualCentavos);

    public long ContarVencendoEmAte(int dias, DateOnly hoje) => ListarTodas()
        .Count(compra =>
        {
            long diasAteVencimento = compra.DiasAteVencimento(hoje);
            return diasAteVencimento >= 0 && diasAteVencimento <= dias && compra.ParcelasRestantes > 0;
        });

    // ── Internos ──────────────────────────────────────────────────────────

    private void RegistrarCompra(CompraCartaoCredito compra)
    {
        // Modelo D-14: o cadastro NÃO lança o valor total. Apenas a entrada é
        // movimentada (à vista); o financiamento é rastreio de dívida em
        // "Em aberto" e sai da carteira quando as parcelas são pagas.
        repository.Inserir(compra);

        if (compra.ValorEntradaCentavos > 0)
        {
            RegistrarPagamento(compra.Id, compra.ValorEntradaCentavos, TipoPagamentoCartao.Entrada,
                DateOnly.FromDateTime(DateTime.Today), $"Entrada: {compra.Nome}");
        }
    }

    private void AtualizarCompra(CompraCartaoCredito nova)
    {
        var atual = repository.BuscarPorId(nova.Id)
            ?? throw new ArgumentException("Compra não encontrada");

        if (atual.TransacaoId is not null)
        {
            // Legado (D-10): a movimentação do total permanece; edição reajusta
            // preservando a competência (D-13). Mudanças em "Parcelas já pagas"
            // NÃO geram movimento — o total já saiu da carteira no cadastro.
            nova = ReajustarMovimentacaoLegado(atual, nova);
            repository.Atualizar(nova);
            return;
        }

        ReajustarEntrada(atual, nova);
        AplicarVariacaoParcelas(atual, nova);
        repository.Atualizar(nova);
    }

    /// <summary>Entrada alterada: estorna o pagamento de entrada original e
    /// registra outro com o novo valor (mantendo a data de competência).</summary>
    private void ReajustarEntrada(CompraCartaoCredito atual, CompraCartaoCredito nova)
    {
        if (atual.ValorEntradaCentavos == nova.ValorEntradaCentavos)
        {
            return;
        }

        var entrada = pagamentos.BuscarEntrada(nova.Id);
        DateOnly dataCompetencia = entrada?.Data ?? DateOnly.FromDateTime(DateTime.Today);

        if (entrada is not null)
        {
            pagamentos.Deletar(entrada.Id);
            transacoes.ExcluirTransacaoVinculada(entrada.TransacaoId);
        }

        if (nova.ValorEntradaCentavos > 0)
        {
            RegistrarPagamento(nova.Id, nova.ValorEntradaCentavos, TipoPagamentoCartao.Entrada,
                dataCompetencia, $"Entrada: {nova.Nome}");
        }
    }

    /// <summary>Variação manual de "Parcelas já pagas": aumento gera uma saída por
    /// parcela (cada pagamento é uma linha em cartao_pagamento — invariante
    /// "1 pagamento = 1 parcela"); redução estorna os pagamentos mais recentes
    /// (LIFO), removendo o pagamento e a movimentação, sem criar receita
    /// (a redução nunca aparecia como "Receita do mês" nem como entrada solta).
    /// Parcelas declaradas no cadastro sem movimentação apenas ajustam o contador.
    /// O valor efetivo com desconto entra via PagarProximaParcela.</summary>
    private void AplicarVariacaoParcelas(CompraCartaoCredito atual, CompraCartaoCredito nova)
    {
        if (atual.ParcelasPagas == nova.ParcelasPagas)
        {
            return;
        }

        long parcela = nova.ValorParcelaCentavos;
        var hoje = DateOnly.FromDateTime(DateTime.Today);

        if (nova.ParcelasPagas > atual.ParcelasPagas)
        {
            for (int i = atual.ParcelasPagas; i < nova.ParcelasPagas; i++)
            {
                RegistrarPagamento(nova.Id, parcela, TipoPagamentoCartao.Parcela, hoje, $"Parcela: {nova.Nome}");
            }

            return;
        }

        int restantes = atual.ParcelasPagas - nova.ParcelasPagas;
        var pagamentosParcela = pagamentos.ListarPorCompra(nova.Id)
            .Where(p => p.Tipo == TipoPagamentoCartao.Parcela)
            .ToList(); // ordem: data, rowid (mais antigos primeiro)

        for (int i = pagamentosParcela.Count - 1; i >= 0 && restantes > 0; i--, restantes--)
        {
            // pagamento primeiro, movimentação depois (FK RESTRICT em cartao_pagamento)
            pagamentos.Deletar(pagamentosParcela[i].Id);
            transacoes.ExcluirTransacaoVinculada(pagamentosParcela[i].TransacaoId);
        }
    }

    /// <summary>Núcleo de todo lançamento de cartão: valida saldo da carteira
    /// (SF-005/D-04 — nenhuma operação pode deixar saldo negativo), cria a
    /// movimentação de saída e registra o pagamento vinculado.</summary>
    private void RegistrarPagamento(Guid compraId, long valorCentavos, TipoPagamentoCartao tipo, DateOnly data, string descricao)
    {
        if (valorCentavos <= 0)
        {
            throw new ArgumentException("Valor deve ser positivo");
        }

        var compra = repository.BuscarPorId(compraId)
            ?? throw new ArgumentException("Compra não encontrada");

        Guid carteiraId = compra.CarteiraId ?? Database.CarteiraBancoId;
        if (valorCentavos > carteiras.CalcularSaldoCarteiraCentavos(carteiraId))
        {
            throw new ArgumentException("Saldo insuficiente");
        }

        var movimentacao = new Transacao(
            Guid.NewGuid(),
            descricao,
            string.Empty,
            valorCentavos,
            TipoTransacao.Saida,
            data,
            null,
            Categoria.Compras,
            carteiraId);

        transacaoRepository.Inserir(movimentacao);
        pagamentos.Inserir(new PagamentoCartao(Guid.NewGuid(), compraId, valorCentavos, data, movimentacao.Id, tipo));
    }

    /// <summary>D-10 legado: substitui a movimentação do valor total, preservando
    /// a competência da movimentação original (D-13).</summary>
    private CompraCartaoCredito ReajustarMovimentacaoLegado(CompraCartaoCredito atual, CompraCartaoCredito nova)
    {
        DateOnly dataMovimentacao = DateOnly.FromDateTime(DateTime.Today);
        var movimentacaoAnterior = MovimentacaoAnterior(atual);
        if (movimentacaoAnterior is not null)
        {
            dataMovimentacao = movimentacaoAnterior.Data;
        }

        EstornarMovimentacao(movimentacaoAnterior);

        var movimentacao = new Transacao(
            Guid.NewGuid(),
            $"Compra no cartão: {nova.Nome}",
            string.Empty,
            nova.ValorTotalCentavos,
            TipoTransacao.Saida,
            dataMovimentacao,
            null,
            Categoria.Compras,
            nova.CarteiraId);

        transacaoRepository.Inserir(movimentacao);
        return nova with { TransacaoId = movimentacao.Id };
    }

    private Transacao? MovimentacaoAnterior(CompraCartaoCredito compra) =>
        compra.TransacaoId is null ? null : transacaoRepository.BuscarPorId(compra.TransacaoId.Value);

    /// <summary>Exclui a movimentação vinculada via TransacaoService: reverte a
    /// meta quando a transação foi reclassificada (SF-006/D-05) e valida
    /// não-negatividade — o DELETE direto no repositório pulava essas regras e
    /// podia criar dinheiro do nada (auditoria 15/11/2026).</summary>
    private void EstornarMovimentacao(Transacao? movimentacaoAnterior)
    {
        if (movimentacaoAnterior is not null)
        {
            transacoes.ExcluirTransacaoVinculada(movimentacaoAnterior.Id);
        }
    }

    private static CompraCartaoCredito Validar(
        Guid? id,
        string nome,
        long valorTotalCentavos,
        long valorEntradaCentavos,
        int parcelas,
        int parcelasPagas,
        DateOnly vencimento,
        Guid? carteiraId)
    {
        if (string.IsNullOrWhiteSpace(nome))
        {
            throw new ArgumentException("Nome não pode estar vazio");
        }

        if (valorTotalCentavos <= 0)
        {
            throw new ArgumentException("Valor deve ser positivo");
        }

        if (valorEntradaCentavos < 0)
        {
            throw new ArgumentException("Entrada não pode ser negativa");
        }

        if (valorEntradaCentavos > valorTotalCentavos)
        {
            throw new ArgumentException("Entrada não pode ser maior que o valor total");
        }

        if (parcelas <= 0)
        {
            throw new ArgumentException("Parcelas devem ser maiores que zero");
        }

        if (parcelasPagas < 0 || parcelasPagas > parcelas)
        {
            throw new ArgumentException("Parcelas pagas deve estar entre 0 e o total de parcelas");
        }

        return new CompraCartaoCredito(
            id ?? Guid.NewGuid(),
            nome.Trim(),
            valorTotalCentavos,
            parcelas,
            vencimento,
            parcelasPagas,
            carteiraId,
            TransacaoId: null,
            valorEntradaCentavos);
    }
}
