using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Tests;

/// <summary>Testes da Fase A (D-14): acordos com entrada × parcelas, pagamento
/// de parcelas com validação de saldo e amortização (quitar última adiantada
/// com desconto). Caso de uso real: acordo Nubank com entrada paga à vista.</summary>
public class CartaoAcordoTests : IDisposable
{
    private readonly TestApp _app = new();
    private static readonly DateOnly Hoje = new(2026, 12, 1);

    // ── Model: parcela sobre o valor financiado ───────────────────────────

    [Fact]
    public void ValorParcela_CalculaSobreValorFinanciado()
    {
        // acordo real: total 1.386,56 − entrada 75,33 = 1.311,23 financiado em 16
        var compra = new CompraCartaoCredito(Guid.NewGuid(), "Acordo", 1386_56, 16, Hoje, ValorEntradaCentavos: 75_33);
        Assert.Equal((1386_56 - 75_33) / 16m, compra.ValorParcelaCentavos / 1m, 0);
        Assert.Equal(1386_56 - 75_33, compra.ValorFinanciadoCentavos);
    }

    [Fact]
    public void ValorParcela_SemEntrada_IgualAoComportamentoAnterior()
    {
        var compra = new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 3, Hoje);
        Assert.Equal(33_33, compra.ValorParcelaCentavos); // arredondamento AwayFromZero mantido
    }

    // ── Cadastro com entrada ──────────────────────────────────────────────

    [Fact]
    public void Cadastrar_AcordoNubank_SaidaSoDaEntrada()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        // cenário do usuário: total 1.386,56, entrada 75,33, 16 parcelas
        _app.Cartao.Salvar(null, "Acordo Nubank", 1386_56, 16, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 75_33);

        Assert.Equal(500_00 - 75_33, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(1386_56 - 75_33, _app.Cartao.CalcularTotalAbertoCentavos()); // financiamento em aberto

        var pagamento = _app.PagamentoRepo.ListarTodas().Single();
        Assert.Equal(TipoPagamentoCartao.Entrada, pagamento.Tipo);
        Assert.Equal(75_33, pagamento.ValorCentavos);
    }

    [Fact]
    public void Cadastrar_EntradaMaiorQueTotal_Recusa()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        var excecao = Assert.Throws<ArgumentException>(() =>
            _app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 100_01));

        Assert.Equal("Entrada deve ser menor que o valor total", excecao.Message);
        Assert.Empty(_app.Cartao.ListarTodas());
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Cadastrar_EntradaIgualAoTotal_RecusaSemFinanciarZero()
    {
        // com entrada igual ao total não sobra valor financiado: o acordo não pode
        // nascer com parcelas em aberto de R$ 0,00 que falham ao pagar (SF-048)
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        var excecao = Assert.Throws<ArgumentException>(() =>
            _app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 100_00));

        Assert.Equal("Entrada deve ser menor que o valor total", excecao.Message);
        Assert.Empty(_app.Cartao.ListarTodas());
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Cadastrar_EntradaUmCentavoMenorQueTotal_FinanciaUmCentavo()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        _app.Cartao.Salvar(null, "X", 100_00, 1, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 99_99);

        var compra = Assert.Single(_app.Cartao.ListarTodas());
        Assert.Equal(1, compra.ValorFinanciadoCentavos);
        Assert.Equal(1, compra.TotalAbertoCentavos);
        Assert.Equal(1, _app.Cartao.CalcularTotalAbertoCentavos());
        Assert.Equal(500_00 - 99_99, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Cadastrar_EntradaNegativa_Recusa()
    {
        Assert.Throws<ArgumentException>(() =>
            _app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: -1));
    }

    [Fact]
    public void Cadastrar_ComParcelasJaPagas_NaoMovimentaOPassado()
    {
        // parcelas pagas antes do registro já saíram do caixa no mundo real:
        // o saldo atual do usuário já é pós-pagamento, então nada é lançado
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        _app.Cartao.Salvar(null, "Acordo", 1600_00, 16, 3, Hoje, Database.CarteiraBancoId);

        Assert.Empty(_app.TransacaoRepo.ListarTodas());
        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(1600_00 - 3 * 100_00, _app.Cartao.CalcularTotalAbertoCentavos());
    }

    // ── Pagar próxima parcela ─────────────────────────────────────────────

    [Fact]
    public void PagarProximaParcela_GeraSaidaEIncrementaPagas()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.Cartao.Salvar(null, "Acordo", 1386_56, 16, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 75_33);
        var compra = _app.Cartao.ListarTodas().Single();

        long parcela = compra.ValorParcelaCentavos;
        _app.Cartao.PagarProximaParcela(compra.Id, parcela);

        Assert.Equal(500_00 - 75_33 - parcela, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(1, _app.Cartao.BuscarPorId(compra.Id)!.ParcelasPagas);

        var pagamento = _app.PagamentoRepo.ListarTodas().Single(p => p.Tipo == TipoPagamentoCartao.Parcela);
        Assert.Equal(parcela, pagamento.ValorCentavos);
    }

    [Fact]
    public void PagarProximaParcela_SemSaldo_RecusaENadaMuda()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 76_00);
        _app.Cartao.Salvar(null, "Acordo", 1386_56, 16, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 75_33);
        var compra = _app.Cartao.ListarTodas().Single();

        // saldo restante (0,67) cobre a entrada mas não a parcela (~81,95)
        var excecao = Assert.Throws<ArgumentException>(() => _app.Cartao.PagarProximaParcela(compra.Id, compra.ValorParcelaCentavos));

        Assert.Equal("Saldo insuficiente", excecao.Message);
        Assert.Equal(0, _app.Cartao.BuscarPorId(compra.Id)!.ParcelasPagas);
        Assert.Single(_app.TransacaoRepo.ListarTodas()); // só a entrada
    }

    [Fact]
    public void PagarProximaParcela_TodasQuitadas_Recusa()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.Cartao.Salvar(null, "X", 100_00, 1, 1, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();

        Assert.Throws<ArgumentException>(() => _app.Cartao.PagarProximaParcela(compra.Id, 10_00));
    }

    [Fact]
    public void PagarProximaParcela_ValorZeroOuNegativo_Recusa()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();

        Assert.Throws<ArgumentException>(() => _app.Cartao.PagarProximaParcela(compra.Id, 0));
        Assert.Throws<ArgumentException>(() => _app.Cartao.PagarProximaParcela(compra.Id, -5_00));
    }

    // ── Amortização: quitar a última adiantada com desconto ───────────────

    [Fact]
    public void Amortizacao_PagarAtualEUltimaComDesconto_QuitaDuasParcelas()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.Cartao.Salvar(null, "Acordo", 1600_00, 16, 0, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();

        // 1º clique: parcela atual cheia (100)
        _app.Cartao.PagarProximaParcela(compra.Id, compra.ValorParcelaCentavos);
        // 2º clique: quita a ÚLTIMA adiantada com desconto (89,90 em vez de 100)
        _app.Cartao.PagarProximaParcela(compra.Id, 89_90);

        var apos = _app.Cartao.BuscarPorId(compra.Id)!;
        Assert.Equal(2, apos.ParcelasPagas);
        Assert.Equal(500_00 - 100_00 - 89_90, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        long pago = _app.Cartao.CalcularTotalPagoCentavos(compra.Id);
        Assert.Equal(189_90, pago);
        // em aberto rastreia por nº de parcelas quitadas: 14 restantes × 100
        Assert.Equal(1400_00, apos.ParcelasRestantes * apos.ValorParcelaCentavos);
    }

    [Fact]
    public void Amortizacao_DescontoNaoGeraDinheiroFantasma()
    {
        // conservação: pagar com desconto não pode inflar o caixa
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 300_00);
        _app.Cartao.Salvar(null, "X", 200_00, 2, 0, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();

        _app.Cartao.PagarProximaParcela(compra.Id, 90_00); // primeira com "desconto"
        Assert.Equal(210_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        _app.Cartao.PagarProximaParcela(compra.Id, 90_00);
        Assert.Equal(120_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    // ── Compatibilidade com registros legados (D-10) ──────────────────────

    [Fact]
    public void Legado_PagarProximaParcela_EhBloqueadoComOrientacao()
    {
        // legado: total já lançado no cadastro — pagar de novo criaria saída dupla
        var movimentacao = new Transacao(
            Guid.NewGuid(), "Compra no cartão: Legado", "", 100_00, TipoTransacao.Saida, Hoje,
            null, Categoria.Compras, Database.CarteiraBancoId);
        _app.TransacaoRepo.Inserir(movimentacao);
        var compra = new CompraCartaoCredito(
            Guid.NewGuid(), "Legado", 100_00, 2, Hoje.AddMonths(1), 0, Database.CarteiraBancoId,
            TransacaoId: movimentacao.Id);
        _app.CartaoRepo.Inserir(compra);

        var excecao = Assert.Throws<ArgumentException>(() => _app.Cartao.PagarProximaParcela(compra.Id, 50_00));

        Assert.Contains("versão anterior", excecao.Message);
        // a movimentação legada vinculada foi criada nesta preparação — continua lá, intocada
        Assert.Single(_app.TransacaoRepo.ListarTodas());
    }

    [Fact]
    public void Legado_EditarPagas_NaoGeraMovimento()
    {
        // legado com a movimentação do total realmente lançada (como na 3.x)
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        var movimentacao = new Transacao(
            Guid.NewGuid(), "Compra no cartão: Legado", "", 100_00, TipoTransacao.Saida, Hoje,
            null, Categoria.Compras, Database.CarteiraBancoId);
        _app.TransacaoRepo.Inserir(movimentacao);
        var compra = new CompraCartaoCredito(
            Guid.NewGuid(), "Legado", 100_00, 2, Hoje.AddMonths(1), 0, Database.CarteiraBancoId,
            TransacaoId: movimentacao.Id);
        _app.CartaoRepo.Inserir(compra);
        Assert.Equal(400_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        // marcar parcela como paga num legado: só reajusta a movimentação do
        // total (D-10) — NÃO gera movimento de parcela extra (D-14)
        _app.Cartao.Salvar(compra.Id, compra.Nome, compra.ValorTotalCentavos, compra.Parcelas, 1, compra.Vencimento, Database.CarteiraBancoId);

        var movimentacoes = _app.TransacaoRepo.ListarTodas();
        Assert.Single(movimentacoes); // movimentação do total reajustada, nada além
        Assert.Equal(100_00, movimentacoes[0].ValorCentavos);
        Assert.Equal(400_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Legado_Excluir_EstornaMovimentacaoDoTotal()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        var movimentacao = new Transacao(
            Guid.NewGuid(), "Compra no cartão: Legado", "", 100_00, TipoTransacao.Saida, Hoje,
            null, Categoria.Compras, Database.CarteiraBancoId);
        _app.TransacaoRepo.Inserir(movimentacao);

        var compra = new CompraCartaoCredito(
            Guid.NewGuid(), "Legado", 100_00, 2, Hoje.AddMonths(1), 0, Database.CarteiraBancoId,
            TransacaoId: movimentacao.Id);
        _app.CartaoRepo.Inserir(compra);
        Assert.Equal(400_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        _app.Cartao.Deletar(compra.Id);

        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
    }

    // ── Conservação geral (reconciliação) ─────────────────────────────────

    [Fact]
    public void CicloCompletoEntradaParcelasExclusao_ConservaODinheiro()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.Cartao.Salvar(null, "Acordo", 400_00, 4, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 50_00);
        var compra = _app.Cartao.ListarTodas().Single();

        _app.Cartao.PagarProximaParcela(compra.Id, 87_50);
        _app.Cartao.PagarProximaParcela(compra.Id, 87_50);
        Assert.Equal(500_00 - 50_00 - 175_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        _app.Cartao.Deletar(compra.Id);

        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
        Assert.Empty(_app.PagamentoRepo.ListarTodas());
    }

    public void Dispose() => _app.Dispose();
}
