using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Tests;

/// <summary>Testes da Fase C (D-19): compromissos recorrentes "A pagar" —
/// dívidas com pessoas fora de banco/cartão (ex.: pix mensal do streaming
/// dividido com amigos) e o rastreio pela próxima ocorrência.</summary>
public class PagamentoPessoalTests : IDisposable
{
    private readonly TestApp _app = new();
    private static readonly DateOnly Hoje = new(2026, 12, 1);

    // ── Cadastro e validações ─────────────────────────────────────────────

    [Fact]
    public void Cadastrar_StreamingComAmigo_Persiste()
    {
        _app.PagamentosPessoais.Salvar(null, "Streaming — João", 19_90, Hoje.AddDays(5), true, "pix pro João todo dia 6");

        var pagamento = _app.PagamentosPessoais.ListarTodas().Single();
        Assert.Equal("Streaming — João", pagamento.Nome);
        Assert.Equal(19_90, pagamento.ValorCentavos);
        Assert.True(pagamento.Ativo);
    }

    [Fact]
    public void Cadastrar_Validacoes_Recusa()
    {
        Assert.Throws<ArgumentException>(() =>
            _app.PagamentosPessoais.Salvar(null, "  ", 19_90, Hoje, true, ""));
        Assert.Throws<ArgumentException>(() =>
            _app.PagamentosPessoais.Salvar(null, "X", 0, Hoje, true, ""));
        Assert.Throws<ArgumentException>(() =>
            _app.PagamentosPessoais.Salvar(null, "X", -5, Hoje, true, ""));
    }

    [Fact]
    public void Cadastrar_NaoMovimentaCarteira()
    {
        // o compromisso é uma anotação/lembrete: o dinheiro só sai quando pago
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        _app.PagamentosPessoais.Salvar(null, "Streaming — João", 19_90, Hoje.AddDays(5), true, "");

        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
    }

    // ── Marcar como pago ──────────────────────────────────────────────────

    [Fact]
    public void MarcarComoPago_GeraSaidaEAvancaVencimento()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.PagamentosPessoais.Salvar(null, "Streaming — João", 19_90, Hoje.AddDays(5), true, "");
        var id = _app.PagamentosPessoais.ListarTodas().Single().Id;

        _app.PagamentosPessoais.MarcarComoPago(id, Database.CarteiraBancoId, registrarTransacao: true);

        var movimentacao = _app.TransacaoRepo.ListarTodas().Single();
        Assert.Equal(19_90, movimentacao.ValorCentavos);
        Assert.Equal(TipoTransacao.Saida, movimentacao.Tipo);
        Assert.Equal("A pagar: Streaming — João", movimentacao.Descricao);
        Assert.Equal(Categoria.Outros, movimentacao.Categoria);

        Assert.Equal(500_00 - 19_90, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        var apos = _app.PagamentosPessoais.BuscarPorId(id)!;
        Assert.Equal(Hoje.AddDays(5).AddMonths(1), apos.ProximoVencimento); // ocorrência do mês seguinte
    }

    [Fact]
    public void MarcarComoPago_SemRegistrarTransacao_AvancaSoOVencimento()
    {
        // o usuário pode ter lançado a saída manualmente em Transações
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.PagamentosPessoais.Salvar(null, "Streaming — João", 19_90, Hoje, true, "");
        var id = _app.PagamentosPessoais.ListarTodas().Single().Id;

        _app.PagamentosPessoais.MarcarComoPago(id, Database.CarteiraBancoId, registrarTransacao: false);

        Assert.Empty(_app.TransacaoRepo.ListarTodas());
        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(Hoje.AddMonths(1), _app.PagamentosPessoais.BuscarPorId(id)!.ProximoVencimento);
    }

    [Fact]
    public void MarcarComoPago_SemSaldo_RecusaENaoAvanca()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 10_00);
        _app.PagamentosPessoais.Salvar(null, "Streaming — João", 19_90, Hoje, true, "");
        var id = _app.PagamentosPessoais.ListarTodas().Single().Id;

        var excecao = Assert.Throws<ArgumentException>(() =>
            _app.PagamentosPessoais.MarcarComoPago(id, Database.CarteiraBancoId, registrarTransacao: true));

        Assert.Equal("Saldo insuficiente", excecao.Message);
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
        Assert.Equal(Hoje, _app.PagamentosPessoais.BuscarPorId(id)!.ProximoVencimento); // não avançou
    }

    [Fact]
    public void MarcarComoPago_RepetidoNoMes_AvancaUmMesPorVez()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.PagamentosPessoais.Salvar(null, "Aluguel do primo", 80_00, Hoje, true, "");
        var id = _app.PagamentosPessoais.ListarTodas().Single().Id;

        _app.PagamentosPessoais.MarcarComoPago(id, Database.CarteiraBancoId, registrarTransacao: true);
        _app.PagamentosPessoais.MarcarComoPago(id, Database.CarteiraBancoId, registrarTransacao: true);

        Assert.Equal(Hoje.AddMonths(2), _app.PagamentosPessoais.BuscarPorId(id)!.ProximoVencimento);
        Assert.Equal(2, _app.TransacaoRepo.ListarTodas().Count); // um lançamento por ocorrência
    }

    // ── Exclusão: transações passadas permanecem ──────────────────────────

    [Fact]
    public void ExcluirCompromisso_NaoEstornaTransacoesPassadas()
    {
        // pagamentos passados saíram de fato: o compromisso é só o lembrete
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.PagamentosPessoais.Salvar(null, "Streaming — João", 19_90, Hoje, true, "");
        var id = _app.PagamentosPessoais.ListarTodas().Single().Id;
        _app.PagamentosPessoais.MarcarComoPago(id, Database.CarteiraBancoId, registrarTransacao: true);

        _app.PagamentosPessoais.Deletar(id);

        Assert.Empty(_app.PagamentosPessoais.ListarTodas());
        var movimentacao = _app.TransacaoRepo.ListarTodas().Single(); // permanece
        Assert.Equal(19_90, movimentacao.ValorCentavos);
        Assert.Equal(500_00 - 19_90, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    // ── Lembretes (banner de próximos pagamentos) ─────────────────────────

    [Fact]
    public void VencendoEmAte_IncluiVencidosEProximos_ExcluiDistantesEInativos()
    {
        _app.PagamentosPessoais.Salvar(null, "Vencido", 10_00, Hoje.AddDays(-2), true, "");
        _app.PagamentosPessoais.Salvar(null, "Hoje", 20_00, Hoje, true, "");
        _app.PagamentosPessoais.Salvar(null, "Em 6 dias", 30_00, Hoje.AddDays(6), true, "");
        _app.PagamentosPessoais.Salvar(null, "Em 10 dias", 40_00, Hoje.AddDays(10), true, "");
        _app.PagamentosPessoais.Salvar(null, "Pausado", 50_00, Hoje.AddDays(-1), ativo: false, comentario: "");

        var proximos = _app.PagamentosPessoais.VencendoEmAte(7, Hoje);

        Assert.Equal(new[] { "Vencido", "Hoje", "Em 6 dias" }, proximos.Select(p => p.Nome).ToArray());
    }

    [Fact]
    public void TotalMensal_SoAtivos()
    {
        _app.PagamentosPessoais.Salvar(null, "A", 10_00, Hoje, true, "");
        _app.PagamentosPessoais.Salvar(null, "B", 20_00, Hoje, true, "");
        _app.PagamentosPessoais.Salvar(null, "C", 40_00, Hoje, false, "");

        Assert.Equal(30_00, _app.PagamentosPessoais.TotalMensalCentavos());
    }

    // ── Status de vencimento (cores do lembrete) ──────────────────────────

    [Fact]
    public void StatusVencimento_MapeiaCoresDoLembrete()
    {
        var vencido = new PagamentoPessoal(Guid.NewGuid(), "X", 10_00, Hoje.AddDays(-1));
        var urgente = new PagamentoPessoal(Guid.NewGuid(), "X", 10_00, Hoje.AddDays(3));
        var distante = new PagamentoPessoal(Guid.NewGuid(), "X", 10_00, Hoje.AddDays(20));

        Assert.Equal(StatusVencimento.Vermelho, vencido.CalcularStatusVencimento(Hoje));
        Assert.Equal("Vencido há 1 dia(s)", vencido.AvisoVencimento(Hoje));
        Assert.Equal(StatusVencimento.Laranja, urgente.CalcularStatusVencimento(Hoje));
        Assert.Equal("Vence em 3 dia(s)", urgente.AvisoVencimento(Hoje));
        Assert.Equal(StatusVencimento.Verde, distante.CalcularStatusVencimento(Hoje));
        Assert.Equal("", distante.AvisoVencimento(Hoje));
    }

    // ── Conservação geral ─────────────────────────────────────────────────

    [Fact]
    public void CicloCompleto_ConservaODinheiro()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 300_00);
        _app.PagamentosPessoais.Salvar(null, "Streaming — João", 19_90, Hoje, true, "");
        var id = _app.PagamentosPessoais.ListarTodas().Single().Id;

        _app.PagamentosPessoais.MarcarComoPago(id, Database.CarteiraBancoId, registrarTransacao: true);
        Assert.Equal(300_00 - 19_90, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        _app.PagamentosPessoais.Deletar(id);
        Assert.Equal(300_00 - 19_90, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    public void Dispose() => _app.Dispose();
}
