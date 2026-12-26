using SlinkyFinance.Data;
using SlinkyFinance.Services;

namespace SlinkyFinance;

/// <summary>Agrega os serviços construídos na inicialização do aplicativo.</summary>
public sealed class Servicos(
    Database db,
    TransacaoService transacoes,
    CarteiraService carteiras,
    MetaService metas,
    CartaoCreditoService cartao,
    EmprestimoService emprestimos,
    PagamentoPessoalService pagamentosPessoais)
{
    public Database Db { get; } = db;
    public TransacaoService Transacoes { get; } = transacoes;
    public CarteiraService Carteiras { get; } = carteiras;
    public MetaService Metas { get; } = metas;
    public CartaoCreditoService Cartao { get; } = cartao;
    public EmprestimoService Emprestimos { get; } = emprestimos;
    public PagamentoPessoalService PagamentosPessoais { get; } = pagamentosPessoais;
}
