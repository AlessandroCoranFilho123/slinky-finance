using SlinkyFinance.Data;
using SlinkyFinance.Services;

namespace SlinkyFinance;

/// <summary>Composição única dos serviços compartilhada por todas as UIs.</summary>
public static class ServicosFactory
{
    public static Servicos Criar(Database db)
    {
        var transacaoRepo = new TransacaoRepository(db);
        var metaRepo = new MetaRepository(db);
        var carteiraRepo = new CarteiraRepository(db);
        var vinculoRepo = new VinculoMovimentacaoRepository(db);
        var carteiras = new CarteiraService(carteiraRepo, transacaoRepo);
        var transacoes = new TransacaoService(db, transacaoRepo, metaRepo, carteiras, vinculoRepo);

        return new Servicos(
            db,
            transacoes,
            carteiras,
            new MetaService(metaRepo),
            new CartaoCreditoService(
                db,
                new CartaoCreditoRepository(db),
                new PagamentoCartaoRepository(db),
                transacaoRepo,
                transacoes,
                carteiras),
            new EmprestimoService(db, new EmprestimoRepository(db), transacaoRepo, transacoes),
            new PagamentoPessoalService(db, new PagamentoPessoalRepository(db), transacaoRepo, carteiras));
    }
}
