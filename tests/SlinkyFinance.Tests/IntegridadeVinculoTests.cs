using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Tests;

/// <summary>
/// Integridade transação ↔ origem (auditorias externa SF-044 e 2026-12 FUNC-01/02/03):
/// excluir a movimentação pela tela de Transações NÃO pode orfanar compra,
/// pagamento de cartão ou empréstimo; a exclusão correta acontece pelo fluxo
/// da origem (que estorna de forma consistente).
/// </summary>
public class IntegridadeVinculoTests : IDisposable
{
    private readonly TestApp _app = new();
    private static readonly DateOnly Hoje = new(2026, 12, 11);

    [Fact]
    public void ExcluirTransacao_DePagamentoDeParcela_EhBloqueada()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 1000_00);
        _app.Cartao.Salvar(null, "Acordo", 1000_00, 10, 0, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();
        _app.Cartao.PagarProximaParcela(compra.Id, 100_00);
        var pagamento = _app.PagamentoRepo.ListarPorCompra(compra.Id).Single();

        var excecao = Assert.Throws<ArgumentException>(
            () => _app.Transacoes.ExcluirTransacao(pagamento.TransacaoId));

        Assert.Contains("cart", excecao.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(_app.TransacaoRepo.BuscarPorId(pagamento.TransacaoId)); // movimentação intacta
        Assert.Single(_app.PagamentoRepo.ListarPorCompra(compra.Id));          // pagamento intacto
        Assert.Equal(1, _app.Cartao.BuscarPorId(compra.Id)!.ParcelasPagas);     // contador intacto
    }

    [Fact]
    public void ExcluirTransacao_DeEntradaDeCompra_EhBloqueada()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 1000_00);
        _app.Cartao.Salvar(null, "Acordo", 500_00, 5, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 100_00);
        var compra = _app.Cartao.ListarTodas().Single();
        var entrada = _app.PagamentoRepo.BuscarEntrada(compra.Id)!;

        Assert.Throws<ArgumentException>(() => _app.Transacoes.ExcluirTransacao(entrada.TransacaoId));
        Assert.Equal(900_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void ExcluirTransacao_DeEmprestimo_EhBloqueada()
    {
        _app.Emprestimos.Salvar(null, TipoEmprestimo.PediEmprestado, "Carlos", 300_00, Hoje, Database.CarteiraBancoId);
        var emprestimo = _app.Emprestimos.ListarTodas().Single();

        Assert.Throws<ArgumentException>(() => _app.Transacoes.ExcluirTransacao(emprestimo.TransacaoId!.Value));

        Assert.Single(_app.Emprestimos.ListarTodas());
        Assert.Equal(300_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void ExcluirTransacao_DeMovimentacaoLegadaDeCompra_EhBloqueada()
    {
        var movimentacao = new Transacao(
            Guid.NewGuid(), "Compra no cartão: Legado", "", 100_00, TipoTransacao.Saida, Hoje,
            null, Categoria.Compras, Database.CarteiraBancoId);
        _app.TransacaoRepo.Inserir(movimentacao);
        _app.CartaoRepo.Inserir(new CompraCartaoCredito(
            Guid.NewGuid(), "Legado", 100_00, 2, Hoje.AddMonths(1), 0,
            Database.CarteiraBancoId, movimentacao.Id));

        Assert.Throws<ArgumentException>(() => _app.Transacoes.ExcluirTransacao(movimentacao.Id));
        Assert.NotNull(_app.TransacaoRepo.BuscarPorId(movimentacao.Id));
    }

    [Fact]
    public void ExcluirTransacao_Comum_ContinuaPermitida()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
        _app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.Salario, 100_00, null, "", Hoje);
        var id = _app.TransacaoRepo.ListarTodas().Single().Id;

        _app.Transacoes.ExcluirTransacao(id);

        Assert.Empty(_app.TransacaoRepo.ListarTodas());
    }

    [Fact]
    public void EstornoPeloFluxoDaCompra_ContinuaFuncionando()
    {
        // o caminho interno (usada por Cartão/Empréstimos) ignora a guarda de vínculo
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        _app.Cartao.Salvar(null, "Notebook", 400_00, 4, 0, Hoje, Database.CarteiraBancoId, valorEntradaCentavos: 100_00);
        var compra = _app.Cartao.ListarTodas().Single();

        _app.Cartao.Deletar(compra.Id);

        Assert.Equal(500_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
        Assert.Empty(_app.PagamentoRepo.ListarTodas());
    }

    [Fact]
    public void SalvarEmprestimo_ComIdInexistente_FalhaSemCriarMovimentacao()
    {
        Assert.Throws<ArgumentException>(() => _app.Emprestimos.Salvar(
            Guid.NewGuid(), TipoEmprestimo.Emprestei, "Fantasma", 100_00, Hoje, Database.CarteiraBancoId));

        Assert.Empty(_app.Emprestimos.ListarTodas());
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
    }

    [Fact]
    public void ReduzirParcelasPagas_EstornaPagamentosERestauraSaldo_NaoContaComoReceita()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 1000_00);
        _app.Cartao.Salvar(null, "Notebook", 1000_00, 10, 0, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();

        // aumenta para 2 parcelas pagas → 2 saídas de 100
        _app.Cartao.Salvar(compra.Id, compra.Nome, 1000_00, 10, 2, compra.Vencimento, Database.CarteiraBancoId);
        Assert.Equal(800_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        // reduz de volta para 1 → o pagamento mais recente é estornado
        _app.Cartao.Salvar(compra.Id, compra.Nome, 1000_00, 10, 1, compra.Vencimento, Database.CarteiraBancoId);

        Assert.Equal(900_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        var pagamentos = _app.PagamentoRepo.ListarPorCompra(compra.Id).Where(p => p.Tipo == TipoPagamentoCartao.Parcela).ToList();
        Assert.Single(pagamentos);
        Assert.Equal(1, _app.Cartao.BuscarPorId(compra.Id)!.ParcelasPagas);

        // nada disso pode aparecer como receita do mês
        var mes = new DateOnly(Hoje.Year, Hoje.Month, 1);
        Assert.Equal(0, _app.Transacoes.CalcularReceitasMes(mes));
    }

    [Fact]
    public void ReduzirParcelasPagas_SemPagamentosReais_SoAjustaContador()
    {
        // parcelas declaradas na criação não têm movimentação — nada a estornar
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 1000_00);
        _app.Cartao.Salvar(null, "Notebook", 1000_00, 10, 2, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();

        _app.Cartao.Salvar(compra.Id, compra.Nome, 1000_00, 10, 1, compra.Vencimento, Database.CarteiraBancoId);

        Assert.Equal(1000_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(1, _app.Cartao.BuscarPorId(compra.Id)!.ParcelasPagas);
        Assert.Empty(_app.PagamentoRepo.ListarPorCompra(compra.Id));
        Assert.Empty(_app.TransacaoRepo.ListarTodas());
    }

    [Fact]
    public void AumentarParcelasPagas_CriaUmaMovimentacaoPorParcela()
    {
        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 1000_00);
        _app.Cartao.Salvar(null, "Notebook", 1000_00, 10, 0, Hoje, Database.CarteiraBancoId);
        var compra = _app.Cartao.ListarTodas().Single();

        _app.Cartao.Salvar(compra.Id, compra.Nome, 1000_00, 10, 3, compra.Vencimento, Database.CarteiraBancoId);

        var parcela = _app.TransacaoRepo.ListarTodas();
        Assert.Equal(3, parcela.Count);
        Assert.All(parcela, t => Assert.Equal(100_00, t.ValorCentavos));
        Assert.Equal(700_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(3, _app.PagamentoRepo.ListarPorCompra(compra.Id).Count(p => p.Tipo == TipoPagamentoCartao.Parcela));
    }

    [Fact]
    public void Transferencias_ComGuidComLetras_SaoSomadasCorretamente()
    {
        // carteira extra cujo GUID contém letras hexadecimais (caso que quebrava o Guid cru)
        var idExtra = new Guid("aaaaaaaa-1111-2222-3333-cccccccccccc");
        using (var cmd = _app.Db.Connection.CreateCommand())
        {
            cmd.CommandText = "INSERT INTO carteira (id, nome, saldo_inicial_centavos) VALUES ($id, 'Auxiliar', 0)";
            cmd.Parameters.AddWithValue("$id", idExtra.ToString());
            cmd.ExecuteNonQuery();
        }

        _app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
        _app.Carteiras.Transferir(Database.CarteiraBancoId, idExtra, 40_00, Hoje, "teste hex");

        Assert.Equal(60_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(40_00, _app.Carteiras.CalcularSaldoCarteiraCentavos(idExtra));
    }

    public void Dispose() => _app.Dispose();
}
