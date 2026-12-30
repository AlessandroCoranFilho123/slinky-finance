using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;
using Xunit;

namespace SlinkyFinance.Tests;

/// <summary>
/// Fortalecimento vindo da auditoria de mutação (Stryker): cada teste aqui prende
/// um mutante que a suíte anterior deixava sobreviver — mensagens de validação
/// exatas, limites de dinheiro (saldo exato), cálculos do modelo de cartão,
/// comentários/descrições de transações de meta, separadores/escapes de
/// exportadores, integridade referencial do banco e rótulos. O contrato vem do
/// código e dos documentos (D-04/SF-005, D-14, D-30, WCAG), nunca da saída
/// observada.
/// </summary>
public class FortalecimentoMutacaoTests
{
    private static readonly DateOnly Hoje = new(2026, 12, 29);

    // ── Modelos: CompraCartaoCredito ───────────────────────────────────────

    [Fact]
    public void Compra_SemParcelas_ZeraParcelaEultima()
    {
        var compra = new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 0, Hoje);
        Assert.Equal(0, compra.ValorParcelaCentavos);
        Assert.Equal(0, compra.ValorUltimaParcelaCentavos);
    }

    [Fact]
    public void Compra_UltimaParcela_AbsorveResiduoDeArredondamento()
    {
        // 100,00 em 3x: parcela 33,33 (2/3 arredondado) e a última fecha o total
        var compra = new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 3, Hoje);
        Assert.Equal(33_33, compra.ValorParcelaCentavos);
        Assert.Equal(33_34, compra.ValorUltimaParcelaCentavos);
        Assert.Equal(100_00, 2 * compra.ValorParcelaCentavos + compra.ValorUltimaParcelaCentavos);
    }

    [Fact]
    public void Compra_SoFaltaUmaParcela_ValorAtualEAUltima()
    {
        var compra = new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 3, Hoje, ParcelasPagas: 2);
        Assert.Equal(1, compra.ParcelasRestantes);
        Assert.Equal(compra.ValorUltimaParcelaCentavos, compra.ValorParcelaAtualCentavos);
        Assert.NotEqual(compra.ValorParcelaCentavos, compra.ValorParcelaAtualCentavos);
    }

    [Fact]
    public void Compra_TotalAberto_FechaComFinanciadoEmQualquerPonto()
    {
        for (int pagas = 0; pagas <= 3; pagas++)
        {
            var compra = new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 3, Hoje, ParcelasPagas: pagas);
            int restantes = 3 - pagas;
            long esperado = restantes == 0
                ? 0
                : (restantes - 1) * compra.ValorParcelaCentavos + compra.ValorUltimaParcelaCentavos;
            Assert.Equal(esperado, compra.TotalAbertoCentavos);
        }
    }

    [Fact]
    public void Compra_StatusVencimento_LimiteDeSeteDiasEQuitada()
    {
        var hoje = new DateOnly(2026, 12, 29);
        Assert.Equal(StatusVencimento.Vermelho,
            new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje).CalcularStatusVencimento(hoje));
        Assert.Equal(StatusVencimento.Vermelho,
            new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje.AddDays(-1)).CalcularStatusVencimento(hoje));
        Assert.Equal(StatusVencimento.Laranja,
            new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje.AddDays(7)).CalcularStatusVencimento(hoje));
        Assert.Equal(StatusVencimento.Verde,
            new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje.AddDays(8)).CalcularStatusVencimento(hoje));

        Assert.Equal("Vence hoje", new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje).AvisoVencimento(hoje));
        Assert.Equal("Vence em 7 dia(s)", new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje.AddDays(7)).AvisoVencimento(hoje));
        Assert.Equal("", new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje.AddDays(8)).AvisoVencimento(hoje));
        Assert.Equal("Vencido há 1 dia(s)", new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 1, hoje.AddDays(-1)).AvisoVencimento(hoje));
    }

    // ── Modelos: Meta ──────────────────────────────────────────────────────

    [Fact]
    public void Meta_IdVazio_GeraGuid()
    {
        var meta = new Meta(Guid.Empty, "X", 100_00, 0);
        Assert.NotEqual(Guid.Empty, meta.Id);
    }

    [Fact]
    public void Meta_SemAlvo_AlcanceZeroENulo()
    {
        Assert.True(new Meta("X", null).SemAlvo);
        Assert.True(new Meta("X", 0).SemAlvo);
        Assert.False(new Meta("X", 100_00).SemAlvo);
    }

    [Fact]
    public void Meta_AdicionarZeroOuNegativo_Recusa()
    {
        var meta = new Meta("X", 100_00);
        Assert.Equal("Valor deve ser positivo", Assert.Throws<ArgumentException>(() => meta.Adicionar(0)).Message);
        Assert.Equal("Valor deve ser positivo", Assert.Throws<ArgumentException>(() => meta.Adicionar(-5)).Message);
    }

    [Fact]
    public void Meta_RetirarZero_RetornaZeroSemAlterar()
    {
        var meta = new Meta("X", 100_00);
        meta.Adicionar(50_00);
        Assert.Equal(0, meta.Retirar(0));
        Assert.Equal(50_00, meta.AtualCentavos);
    }

    // ── Modelos: PagamentoPessoal ──────────────────────────────────────────

    [Fact]
    public void PagamentoPessoal_StatusVencimento_LimiteDeSeteDias()
    {
        var hoje = new DateOnly(2026, 12, 29);
        Assert.Equal(StatusVencimento.Vermelho,
            new PagamentoPessoal(Guid.NewGuid(), "X", 100_00, hoje).CalcularStatusVencimento(hoje));
        Assert.Equal(StatusVencimento.Laranja,
            new PagamentoPessoal(Guid.NewGuid(), "X", 100_00, hoje.AddDays(7)).CalcularStatusVencimento(hoje));
        Assert.Equal(StatusVencimento.Verde,
            new PagamentoPessoal(Guid.NewGuid(), "X", 100_00, hoje.AddDays(8)).CalcularStatusVencimento(hoje));

        Assert.Equal("Vence hoje", new PagamentoPessoal(Guid.NewGuid(), "X", 100_00, hoje).AvisoVencimento(hoje));
        Assert.Equal("Vence em 7 dia(s)", new PagamentoPessoal(Guid.NewGuid(), "X", 100_00, hoje.AddDays(7)).AvisoVencimento(hoje));
        Assert.Equal("", new PagamentoPessoal(Guid.NewGuid(), "X", 100_00, hoje.AddDays(8)).AvisoVencimento(hoje));
        Assert.Equal("Vencido há 2 dia(s)", new PagamentoPessoal(Guid.NewGuid(), "X", 100_00, hoje.AddDays(-2)).AvisoVencimento(hoje));
    }

    // ── CartaoCreditoService: mensagens, limites e exclusão ────────────────

    [Theory]
    [InlineData("", 100_00, 0, 2, 0, "Nome não pode estar vazio")]
    [InlineData("X", 0, 0, 2, 0, "Valor deve ser positivo")]
    [InlineData("X", 100_00, -1, 2, 0, "Entrada não pode ser negativa")]
    [InlineData("X", 100_00, 0, 0, 0, "Parcelas devem ser maiores que zero")]
    [InlineData("X", 100_00, 0, 2, 3, "Parcelas pagas deve estar entre 0 e o total de parcelas")]
    [InlineData("X", 100_00, 0, 2, -1, "Parcelas pagas deve estar entre 0 e o total de parcelas")]
    public void Cartao_Validar_MensagensExatasENadaPersiste(
        string nome, long total, long entrada, int parcelas, int pagas, string mensagem)
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        var ex = Assert.Throws<ArgumentException>(() =>
            app.Cartao.Salvar(null, nome, total, parcelas, pagas, Hoje.AddMonths(1), Database.CarteiraBancoId, entrada));

        Assert.Equal(mensagem, ex.Message);
        Assert.Empty(app.Cartao.ListarTodas());
        Assert.Empty(app.PagamentoRepo.ListarTodas());
        Assert.Equal(500_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Cartao_PagarTodasQuitadas_RecusaComMensagem()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 1, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());
        app.Cartao.PagarProximaParcela(compra.Id, 100_00);

        var ex = Assert.Throws<ArgumentException>(() => app.Cartao.PagarProximaParcela(compra.Id, 100_00));
        Assert.Equal("Todas as parcelas já foram pagas", ex.Message);
    }

    [Fact]
    public void Cartao_PagarValorZero_RecusaComMensagem()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        var ex = Assert.Throws<ArgumentException>(() => app.Cartao.PagarProximaParcela(compra.Id, 0));
        Assert.Equal("Valor deve ser positivo", ex.Message);
        Assert.Empty(app.TransacaoRepo.ListarRecentes(10));
    }

    [Fact]
    public void Cartao_PagarSaldoExato_Permite()
    {
        using var app = new TestApp();
        // saldo exatamente igual à parcela: pagar não pode ser recusado (limite)
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
        app.Cartao.Salvar(null, "X", 100_00, 1, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        app.Cartao.PagarProximaParcela(compra.Id, 100_00);

        Assert.Equal(0, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(1, app.Cartao.BuscarPorId(compra.Id)!.ParcelasPagas);
    }

    [Fact]
    public void Cartao_ExcluirCompraNova_RemoveCompraPagamentosEMovimentacoes()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId, valorEntradaCentavos: 20_00);
        var compra = Assert.Single(app.Cartao.ListarTodas());
        app.Cartao.PagarProximaParcela(compra.Id, 50_00);
        Assert.Equal(430_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        app.Cartao.Deletar(compra.Id);

        Assert.Empty(app.Cartao.ListarTodas());
        Assert.Empty(app.PagamentoRepo.ListarTodas());
        Assert.Empty(app.TransacaoRepo.ListarRecentes(10));
        Assert.Equal(500_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Cartao_ContarVencendoEmAte_IncluiHojeESete_ExcluiOitoEQuitadas()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 5000_00);
        app.Cartao.Salvar(null, "Hoje", 100_00, 1, 0, Hoje, Database.CarteiraBancoId);
        app.Cartao.Salvar(null, "Em7", 100_00, 1, 0, Hoje.AddDays(7), Database.CarteiraBancoId);
        app.Cartao.Salvar(null, "Em8", 100_00, 1, 0, Hoje.AddDays(8), Database.CarteiraBancoId);
        app.Cartao.Salvar(null, "Quitada", 100_00, 1, 0, Hoje, Database.CarteiraBancoId);
        app.Cartao.PagarProximaParcela(app.Cartao.ListarTodas().Single(c => c.Nome == "Quitada").Id, 100_00);

        Assert.Equal(2, app.Cartao.ContarVencendoEmAte(7, Hoje));
    }

    [Fact]
    public void Cartao_EditarCompraNova_PersistaAlteracoes()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "Antigo", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        app.Cartao.Salvar(compra.Id, "Novo", 120_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);

        var apos = app.Cartao.BuscarPorId(compra.Id)!;
        Assert.Equal("Novo", apos.Nome);
        Assert.Equal(120_00, apos.ValorTotalCentavos);
    }

    [Fact]
    public void Cartao_EditarLegado_ReajustaMovimentacaoComNomeNovo()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        var movimentacao = new Transacao(
            Guid.NewGuid(), "Compra no cartão: Antigo", "", 100_00, TipoTransacao.Saida, Hoje,
            null, Categoria.Compras, Database.CarteiraBancoId);
        app.TransacaoRepo.Inserir(movimentacao);
        var compra = new CompraCartaoCredito(
            Guid.NewGuid(), "Antigo", 100_00, 2, Hoje.AddMonths(1), 0, Database.CarteiraBancoId,
            TransacaoId: movimentacao.Id);
        app.CartaoRepo.Inserir(compra);

        app.Cartao.Salvar(compra.Id, "Novo", 120_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);

        Assert.Equal("Novo", app.Cartao.BuscarPorId(compra.Id)!.Nome);
        var movimentacoes = app.TransacaoRepo.ListarRecentes(10);
        var unica = Assert.Single(movimentacoes);
        Assert.Equal("Compra no cartão: Novo", unica.Descricao);
        Assert.Equal("", unica.Comentario);
        Assert.Equal(120_00, unica.ValorCentavos);
        Assert.Equal(380_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    // ── CarteiraService: mensagens e limite de saldo ───────────────────────

    [Fact]
    public void Carteira_SaldoInicialNegativo_RecusaComMensagem()
    {
        using var app = new TestApp();
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, -1));
        Assert.Equal("Saldo inicial não pode ser negativo", ex.Message);
    }

    [Fact]
    public void Carteira_Transferir_MensagensExatas()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);

        Assert.Equal("Escolha carteiras diferentes", Assert.Throws<ArgumentException>(() =>
            app.Carteiras.Transferir(Database.CarteiraBancoId, Database.CarteiraBancoId, 10_00, Hoje, "")).Message);

        Assert.Equal("Valor deve ser positivo", Assert.Throws<ArgumentException>(() =>
            app.Carteiras.Transferir(Database.CarteiraBancoId, Database.CarteiraDinheiroFisicoId, 0, Hoje, "")).Message);

        Assert.Equal("Saldo insuficiente na carteira de origem", Assert.Throws<ArgumentException>(() =>
            app.Carteiras.Transferir(Database.CarteiraBancoId, Database.CarteiraDinheiroFisicoId, 100_01, Hoje, "")).Message);
    }

    [Fact]
    public void Carteira_TransferirSaldoExato_Permite()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);

        app.Carteiras.Transferir(Database.CarteiraBancoId, Database.CarteiraDinheiroFisicoId, 100_00, Hoje, "todo");

        Assert.Equal(0, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(100_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));
    }

    [Fact]
    public void Carteira_TransferirComentarioNulo_PersisteVazio()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);

        app.Carteiras.Transferir(Database.CarteiraBancoId, Database.CarteiraDinheiroFisicoId, 10_00, Hoje, null!);

        // o repositório não expõe leitura de transferência: lê o commit direto no
        // banco do teste (conexão separada só de leitura após o commit)
        using var leitura = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={app.Db.CaminhoBanco};Mode=ReadOnly;Pooling=false");
        leitura.Open();
        using var comando = leitura.CreateCommand();
        comando.CommandText = "SELECT comentario FROM transferencia_carteira";
        string comentario = (string)comando.ExecuteScalar()!;
        Assert.Equal("", comentario);
    }

    // ── TransacaoService: mensagens, meta nula, trim e limites ─────────────

    [Theory]
    [InlineData(0, "Valores devem ser positivos")]
    [InlineData(-5, "Valores devem ser positivos")]
    public void Transacao_RegistrarValorInvalido_MensagemExata(long valor, string mensagem)
    {
        using var app = new TestApp();
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, valor, null, "", Hoje));
        Assert.Equal(mensagem, ex.Message);
    }

    [Fact]
    public void Transacao_CategoriaIncompativel_RecusaComMensagem()
    {
        using var app = new TestApp();
        // AdicionarMeta só é válida para saída (D-05/SF-029)
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.AdicionarMeta, 10_00, null, "", Hoje));
        Assert.Equal("Categoria incompatível com o tipo de transação", ex.Message);
    }

    [Fact]
    public void Transacao_CategoriaMetaNula_LancaArgumentNullException()
    {
        using var app = new TestApp();
        Assert.Throws<ArgumentNullException>(() =>
            app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 10_00, null, "", Hoje));
        Assert.Throws<ArgumentNullException>(() =>
            app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.RetirarMeta, 10_00, null, "", Hoje));
        Assert.Throws<ArgumentNullException>(() =>
            app.Transacoes.Atualizar(Guid.NewGuid(), TipoTransacao.Saida, Categoria.AdicionarMeta, 10_00, null, "", Hoje));
    }

    [Fact]
    public void Transacao_AplicarMeta_ComentarioTrimadoEDescricaoExata()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Metas.CriarMeta("Viagem", 1000_00);
        var meta = Assert.Single(app.Metas.ListarTodasMetas());

        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 300_00, meta, "  poupança  ", Hoje);

        var lancamento = Assert.Single(app.TransacaoRepo.ListarRecentes(10));
        Assert.Equal("Aplicação em meta: Viagem", lancamento.Descricao);
        Assert.Equal("poupança", lancamento.Comentario);
        Assert.Equal(300_00, app.Metas.BuscarPorId(meta.Id)!.AtualCentavos);
        Assert.Equal(200_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Transacao_ResgatarMeta_ComentarioTrimadoEDescricaoExata()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Metas.CriarMeta("Viagem", 1000_00);
        var meta = Assert.Single(app.Metas.ListarTodasMetas());
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 100_00, meta, "", Hoje);

        app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.RetirarMeta, 40_00, meta, "  parte  ", Hoje);

        var lancamento = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Entrada);
        Assert.Equal("Resgate de meta: Viagem", lancamento.Descricao);
        Assert.Equal("parte", lancamento.Comentario);
        Assert.Equal(60_00, app.Metas.BuscarPorId(meta.Id)!.AtualCentavos);
    }

    [Fact]
    public void Transacao_AplicarMetaJaAlcancada_RecusaComMensagem()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Metas.CriarMeta("Viagem", 100_00);
        var meta = Assert.Single(app.Metas.ListarTodasMetas());
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 100_00, meta, "", Hoje);

        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 50_00, meta, "", Hoje));
        Assert.Equal("Meta já alcançada", ex.Message);
    }

    [Fact]
    public void Transacao_ResgatarMetaSemSaldo_RecusaComMensagem()
    {
        using var app = new TestApp();
        app.Metas.CriarMeta("Viagem", 1000_00);
        var meta = Assert.Single(app.Metas.ListarTodasMetas()); // nada aplicado: resgate retorna 0

        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.RetirarMeta, 50_00, meta, "", Hoje));
        Assert.Equal("Valor deve ser maior que 0", ex.Message);
    }

    [Fact]
    public void Transacao_ExcluirEntradaQueDeixariaSaldoNegativo_RecusaComMensagem()
    {
        using var app = new TestApp();
        // saldo inicial 0: entrada +100 e saída -100 deixam saldo 0; excluir a
        // entrada levaria a -100 e precisa ser bloqueada (SF-005/D-04)
        app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.Salario, 100_00, null, "", Hoje);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje);
        var entrada = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Entrada);

        var ex = Assert.Throws<ArgumentException>(() => app.Transacoes.ExcluirTransacao(entrada.Id));

        Assert.Equal("Operação bloqueada: excluir esta entrada deixaria a carteira com saldo negativo.", ex.Message);
        Assert.Single(app.TransacaoRepo.ListarRecentes(10), t => t.Tipo == TipoTransacao.Entrada);
    }

    [Fact]
    public void Transacao_AtualizarSaidaAteOSaldoExato_Permite()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 200_00);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje);
        var saida = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Saida);

        // remover a original devolve os 100 ao saldo "sem ela" (200); atualizar
        // para exatamente 200 é o limite e não pode ser recusado
        app.Transacoes.Atualizar(saida.Id, TipoTransacao.Saida, Categoria.Alimentacao, 150_00, null, "", Hoje);
        app.Transacoes.Atualizar(saida.Id, TipoTransacao.Saida, Categoria.Alimentacao, 200_00, null, "", Hoje);

        Assert.Equal(0, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    [Fact]
    public void Transacao_AtualizarSaidaAcimaDoSaldoExato_Recusa()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
        app.Metas.CriarMeta("Viagem", 1000_00);
        var meta = Assert.Single(app.Metas.ListarTodasMetas());
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 100_00, meta, "", Hoje);
        var lancamento = app.TransacaoRepo.ListarRecentes(10).Single();

        // saldo sem a original = 100; aplicar 150 estoura o saldo e a edição falha
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Atualizar(lancamento.Id, TipoTransacao.Saida, Categoria.AdicionarMeta, 150_00, meta, "", Hoje));
        Assert.Equal("Saldo insuficiente", ex.Message);
    }

    [Fact]
    public void Transacao_AtualizarValorZero_RecusaComMensagem()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 200_00);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje);
        var saida = app.TransacaoRepo.ListarRecentes(10).Single();

        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Atualizar(saida.Id, TipoTransacao.Saida, Categoria.Alimentacao, 0, null, "", Hoje));
        Assert.Equal("Valores devem ser positivos", ex.Message);
    }

    // ── MetaService / EmprestimoService / PagamentoPessoalService ──────────

    [Fact]
    public void MetaService_MensagensExatas()
    {
        using var app = new TestApp();
        Assert.Equal("Nome não pode estar vazio",
            Assert.Throws<ArgumentException>(() => app.Metas.CriarMeta("  ", 100_00)).Message);
        Assert.Equal("Valor alvo deve ser positivo",
            Assert.Throws<ArgumentException>(() => app.Metas.CriarMeta("X", 0)).Message);
        Assert.Equal("Meta deve ter valor alvo",
            Assert.Throws<ArgumentException>(() => app.Metas.AtualizarMeta(new Meta(Guid.NewGuid(), "X", null, 0))).Message);
    }

    [Fact]
    public void EmprestimoService_MensagensExatas()
    {
        using var app = new TestApp();
        Assert.Equal("Nome não pode estar vazio", Assert.Throws<ArgumentException>(() =>
            app.Emprestimos.Salvar(null, TipoEmprestimo.Emprestei, " ", 100_00, Hoje, Database.CarteiraBancoId)).Message);
        Assert.Equal("Valor deve ser positivo", Assert.Throws<ArgumentException>(() =>
            app.Emprestimos.Salvar(null, TipoEmprestimo.Emprestei, "X", 0, Hoje, Database.CarteiraBancoId)).Message);
        Assert.Equal("Empréstimo não encontrado", Assert.Throws<ArgumentException>(() =>
            app.Emprestimos.Salvar(Guid.NewGuid(), TipoEmprestimo.Emprestei, "X", 100_00, Hoje, Database.CarteiraBancoId)).Message);
    }

    [Fact]
    public void EmprestimoService_Movimentacao_ComentarioVazio()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);

        app.Emprestimos.Salvar(null, TipoEmprestimo.Emprestei, "Ana", 100_00, Hoje, Database.CarteiraBancoId);

        var lancamento = Assert.Single(app.TransacaoRepo.ListarRecentes(10));
        Assert.Equal("", lancamento.Comentario);
        Assert.Equal("Empréstimo concedido: Ana", lancamento.Descricao);
    }

    [Fact]
    public void PagamentoPessoalService_MensagensExatas()
    {
        using var app = new TestApp();
        Assert.Equal("Nome não pode estar vazio", Assert.Throws<ArgumentException>(() =>
            app.PagamentosPessoais.Salvar(null, " ", 100_00, Hoje, true, "")).Message);
        Assert.Equal("Valor deve ser positivo", Assert.Throws<ArgumentException>(() =>
            app.PagamentosPessoais.Salvar(null, "X", 0, Hoje, true, "")).Message);
    }

    [Fact]
    public void PagamentoPessoalService_MarcarPagoSaldoExato_Permite()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 55_00);
        app.PagamentosPessoais.Salvar(null, "Streaming", 55_00, Hoje.AddDays(5), true, "");
        var pagamento = Assert.Single(app.PagamentosPessoais.ListarTodas());

        app.PagamentosPessoais.MarcarComoPago(pagamento.Id, Database.CarteiraBancoId, true);

        Assert.Equal(0, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Equal(Hoje.AddDays(5).AddMonths(1), app.PagamentosPessoais.BuscarPorId(pagamento.Id)!.ProximoVencimento);
    }

    [Fact]
    public void PagamentoPessoalService_VencendoEmAte_LimiteExatoInclui()
    {
        using var app = new TestApp();
        app.PagamentosPessoais.Salvar(null, "Em5", 10_00, Hoje.AddDays(5), true, "");
        app.PagamentosPessoais.Salvar(null, "Em6", 10_00, Hoje.AddDays(6), true, "");

        Assert.Equal(new[] { "Em5" }, app.PagamentosPessoais.VencendoEmAte(5, Hoje).Select(p => p.Nome));
    }

    [Fact]
    public void PagamentoPessoalService_Salvar_IdNuloGeraGuidEEhTrim()
    {
        using var app = new TestApp();

        app.PagamentosPessoais.Salvar(null, "  Streaming  ", 55_00, Hoje, true, "  plano  ");

        var salvo = Assert.Single(app.PagamentosPessoais.ListarTodas());
        Assert.NotEqual(Guid.Empty, salvo.Id);
        Assert.Equal("Streaming", salvo.Nome);
        Assert.Equal("plano", salvo.Comentario);
    }

    // ── ValorMonetario: mensagens e limites ────────────────────────────────

    [Theory]
    [InlineData("abc")]
    [InlineData("1,234")]
    [InlineData("1.23.44")]
    [InlineData("-5")]
    [InlineData("1,23,45")]
    public void ValorMonetario_Invalido_MensagemExata(string texto)
    {
        Assert.Equal("Valor inválido", Assert.Throws<ArgumentException>(() => ValorMonetario.ParseCentavos(texto)).Message);
    }

    [Fact]
    public void ValorMonetario_ZeroEParsadoComoZero()
    {
        Assert.Equal(0, ValorMonetario.ParseCentavos("0"));
    }

    [Fact]
    public void ValorMonetario_LimiteSuperiorExato_EhPermitido()
    {
        // centavos == long.MaxValue é o limite superior válido (não pode recusar)
        Assert.Equal(long.MaxValue, ValorMonetario.ParseCentavos("92233720368547758,07"));
    }

    [Fact]
    public void ValorMonetario_AcimaDoLimiteSuperior_Recusa()
    {
        Assert.Equal("Valor inválido",
            Assert.Throws<ArgumentException>(() => ValorMonetario.ParseCentavos("9223372036854775807,00")).Message);
    }

    [Fact]
    public void ValorMonetario_DigitosDemaisEstouramDecimal_Recusa()
    {
        Assert.Equal("Valor inválido",
            Assert.Throws<ArgumentException>(() => ValorMonetario.ParseCentavos("7900000000000000000000000000,00")).Message);
    }

    // ── ContrasteCores: fórmula WCAG e validação ───────────────────────────

    [Fact]
    public void ContrasteCores_Luminancia_PretoEBRanco()
    {
        Assert.Equal(0.0, ContrasteCores.Luminancia(0, 0, 0), 6);
        Assert.Equal(1.0, ContrasteCores.Luminancia(255, 255, 255), 6);
        Assert.Equal(21.0, ContrasteCores.TaxaContraste("#FFFFFF", "#000000"), 6);
    }

    [Fact]
    public void ContrasteCores_HexVazio_Lanca()
    {
        Assert.ThrowsAny<ArgumentException>(() => ContrasteCores.ParseRgb(""));
        Assert.ThrowsAny<ArgumentException>(() => ContrasteCores.ParseRgb(null!));
    }

    // ── PlatformPaths: override e precedência ──────────────────────────────

    [Fact]
    public void PlatformPaths_DataDirectory_UsaOverrideDeAmbiente()
    {
        string alvo = Path.Combine(Path.GetTempPath(), "slinky-datadir-" + Guid.NewGuid().ToString("N"));
        string? original = Environment.GetEnvironmentVariable("SLINKYFINANCE_DATA_DIR");
        try
        {
            Environment.SetEnvironmentVariable("SLINKYFINANCE_DATA_DIR", alvo);
            Assert.Equal(alvo, PlatformPaths.DataDirectory);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SLINKYFINANCE_DATA_DIR", original);
        }
    }

    [Fact]
    public void PlatformPaths_ApplicationDataTemPrecedenciaSobrePerfil()
    {
        string resultado = PlatformPaths.ResolveDirectory(
            isWindows: true,
            applicationData: @"D:\dados\roaming",
            xdgHome: null,
            userProfile: @"C:\Users\outro",
            unixFallback: ".local/share");

        Assert.Equal(Path.Combine(@"D:\dados\roaming", "SlinkyFinance"), resultado);
    }

    [Fact]
    public void PlatformPaths_PerfilAusente_Lanca()
    {
        Assert.Throws<InvalidOperationException>(() => PlatformPaths.ResolveDirectory(
            isWindows: false, applicationData: null, xdgHome: null, userProfile: null, unixFallback: ".config"));
        Assert.Throws<InvalidOperationException>(() => PlatformPaths.ResolveDirectory(
            isWindows: false, applicationData: null, xdgHome: null, userProfile: "", unixFallback: ".config"));
    }

    // ── Categoria: rótulos ─────────────────────────────────────────────────

    [Fact]
    public void Categoria_TodosRomulosNaoVaziosEExatos()
    {
        Assert.Equal("Salário", Categoria.Salario.NomeExibicao());
        Assert.Equal("Alimentação", Categoria.Alimentacao.NomeExibicao());
        Assert.Equal("Água", Categoria.Agua.NomeExibicao());
        Assert.Equal("Aplicar em meta", Categoria.AdicionarMeta.NomeExibicao());
        Assert.Equal("Resgatar meta", Categoria.RetirarMeta.NomeExibicao());

        foreach (Categoria categoria in Enum.GetValues<Categoria>())
        {
            Assert.False(string.IsNullOrWhiteSpace(categoria.NomeExibicao()), categoria.ToString());
        }
    }

    // ── Exportadores: conteúdo exato ───────────────────────────────────────

    [Fact]
    public void TxtExporter_CabecalhoNumeracaoESeparadores()
    {
        var maisNova = new Transacao(Guid.NewGuid(), "Mercado", "", 50_00, TipoTransacao.Saida, new DateOnly(2026, 12, 20), null, Categoria.Alimentacao, Database.CarteiraBancoId);
        var maisVelha = new Transacao(Guid.NewGuid(), "Salário", "", 100_00, TipoTransacao.Entrada, new DateOnly(2026, 12, 10), null, Categoria.Salario, Database.CarteiraBancoId);

        string texto = TransacaoTxtExporter.Formatar([maisNova, maisVelha]);
        string[] linhas = texto.Split(["\r\n", "\n"], StringSplitOptions.None);

        Assert.Equal("Slinky Finance - Exportação de Transações", linhas[0]);
        Assert.StartsWith("Gerado em: ", linhas[1]);
        Assert.Equal("Quantidade: 2", linhas[2]);
        Assert.StartsWith("Total de Entradas: ", linhas[3]);
        Assert.StartsWith("Total de Saídas: ", linhas[4]);
        Assert.Equal("", linhas[5]); // linha em branco separando o cabeçalho dos itens

        // ordenação por data desc: a mais nova é a 1; separador em branco entre
        // os itens e NENHUM em branco depois do último
        int item1 = Array.IndexOf(linhas, linhas.FirstOrDefault(l => l.StartsWith("1. ")));
        int item2 = Array.IndexOf(linhas, linhas.FirstOrDefault(l => l.StartsWith("2. ")));
        Assert.True(item1 >= 0 && item2 > item1, "numeração 1./2. ausente ou fora de ordem");
        Assert.Contains("Mercado", linhas[item1]);
        Assert.Contains("Salário", linhas[item2]);
        // bloco de cada item = linha numerada + categoria (sem comentário); o
        // separador em branco vai ENTRE os itens e nunca depois do último
        Assert.Equal("", linhas[item1 + 2]);
        string ultimoNaoVazio = linhas.Last(l => !string.IsNullOrWhiteSpace(l));
        Assert.StartsWith("Categoria: ", ultimoNaoVazio);
        Assert.False(texto.EndsWith("\r\n\r\n") || texto.EndsWith("\n\n"),
            "não deve haver linha em branco após o último item");
    }

    [Fact]
    public void CsvExporter_CamposComPontoEVirgulaSaoEscapados()
    {
        var transacao = new Transacao(Guid.NewGuid(), "Compra \"barata\"; de teste", "", 50_00, TipoTransacao.Saida, new DateOnly(2026, 12, 20), null, Categoria.Alimentacao, Database.CarteiraBancoId);

        string csv = TransacaoCsvExporter.Formatar([transacao]);
        string linha = csv.Split(["\r\n", "\n"], StringSplitOptions.RemoveEmptyEntries)
            .Single(l => l.Contains("barata"));

        Assert.Contains("\"Compra \"\"barata\"\"; de teste\"", linha);
    }

    // ── Vínculos: descrições exatas ────────────────────────────────────────

    [Fact]
    public void Vinculo_DescreveEmprestimoEPagamentoECartaoLegado()
    {
        using var app = new TestApp();
        var vinculos = new VinculoMovimentacaoRepository(app.Db);

        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Emprestimos.Salvar(null, TipoEmprestimo.Emprestei, "Ana", 100_00, Hoje, Database.CarteiraBancoId);
        var emprestimo = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Categoria == Categoria.Emprestimo);
        Assert.Equal("um empréstimo", vinculos.DescreverVinculo(emprestimo.Id));

        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId, valorEntradaCentavos: 20_00);
        var compra = Assert.Single(app.Cartao.ListarTodas());
        var pagamentoEntrada = app.PagamentoRepo.ListarPorCompra(compra.Id).Single(p => p.Tipo == TipoPagamentoCartao.Entrada);
        Assert.Equal("um pagamento de cartão (entrada ou parcela)", vinculos.DescreverVinculo(pagamentoEntrada.TransacaoId));

        var movimentacaoLegada = new Transacao(Guid.NewGuid(), "Compra no cartão: Legado", "", 100_00, TipoTransacao.Saida, Hoje, null, Categoria.Compras, Database.CarteiraBancoId);
        app.TransacaoRepo.Inserir(movimentacaoLegada);
        app.CartaoRepo.Inserir(new CompraCartaoCredito(Guid.NewGuid(), "Legado", 100_00, 2, Hoje.AddMonths(1), 0, Database.CarteiraBancoId, TransacaoId: movimentacaoLegada.Id));
        Assert.Equal("uma compra no cartão (lançamento do valor total)", vinculos.DescreverVinculo(movimentacaoLegada.Id));
    }

    // ── Repositório de cartão: carteira lida/escrita ───────────────────────

    [Fact]
    public void Cartao_CarteiraEspecificaEPadraoSaoPersistidosELidos()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 500_00);

        app.Cartao.Salvar(null, "Específica", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraDinheiroFisicoId);
        app.Cartao.Salvar(null, "Padrão", 100_00, 2, 0, Hoje.AddMonths(1), null);

        var especifica = app.Cartao.ListarTodas().Single(c => c.Nome == "Específica");
        var padrao = app.Cartao.ListarTodas().Single(c => c.Nome == "Padrão");

        Assert.Equal(Database.CarteiraDinheiroFisicoId, especifica.CarteiraId);
        Assert.Equal(Database.CarteiraBancoId, padrao.CarteiraId);
    }

    [Fact]
    public void Cartao_SemEntrada_BuscarEntradaRetornaNullEEdicaoFunciona()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        Assert.Null(app.PagamentoRepo.BuscarEntrada(compra.Id));

        // editar passando entrada: como não havia entrada, não há estorno para falhar
        app.Cartao.Salvar(compra.Id, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId, valorEntradaCentavos: 30_00);

        Assert.Equal(30_00, app.Cartao.BuscarPorId(compra.Id)!.ValorEntradaCentavos);
        Assert.NotNull(app.PagamentoRepo.BuscarEntrada(compra.Id));
    }

    // ── Database: integridade referencial, rollback e criação de pasta ─────

    [Fact]
    public void Database_ChaveEstrangeiraInexistente_RecusaInsercao()
    {
        using var app = new TestApp();

        // meta_id aponta para meta inexistente: a FK do banco (PRAGMA foreign_keys=ON)
        // precisa recusar — sem o PRAGMA a inserção passaria e corromperia o vínculo
        Assert.ThrowsAny<Microsoft.Data.Sqlite.SqliteException>(() => app.TransacaoRepo.Inserir(new Transacao(
            Guid.NewGuid(), "Órfã", "", 10_00, TipoTransacao.Saida, Hoje,
            MetaId: Guid.NewGuid(), Categoria.Alimentacao, Database.CarteiraBancoId)));

        Assert.Empty(app.TransacaoRepo.ListarRecentes(10));
    }

    [Fact]
    public void Database_TransacaoComFalha_RollbackNaoPersisteNada()
    {
        using var app = new TestApp();

        Assert.Throws<InvalidOperationException>(() => app.Db.EmTransacao(() =>
        {
            app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Dentro", "", 10_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
            throw new InvalidOperationException("falha simulada");
        }));

        Assert.Empty(app.TransacaoRepo.ListarRecentes(10));
    }

    [Fact]
    public void Database_PastaInexistente_CriaPastaEArquivo()
    {
        string dir = Path.Combine(Path.GetTempPath(), "slinky-db-pasta-" + Guid.NewGuid().ToString("N"), "sub", "pasta");
        try
        {
            using var db = new Database(Path.Combine(dir, "banco.db"));
            db.Initialize();
            Assert.True(File.Exists(db.CaminhoBanco));
        }
        finally
        {
            try { Directory.Delete(Path.GetDirectoryName(dir)!, recursive: true); } catch (IOException) { }
        }
    }

    // ── Backup: poda mesmo quando o destino do dia já existe ───────────────

    [Fact]
    public void Backup_DestinoExistePodaAntigos()
    {
        using var app = new TestApp();
        string pasta = Path.Combine(Path.GetTempPath(), "slinky-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pasta);
        try
        {
            for (int i = 1; i <= 8; i++)
            {
                string antigo = Path.Combine(pasta, $"financas-2026-01-{i:00}.db");
                File.WriteAllText(antigo, "lixo");
                File.SetLastWriteTime(antigo, new DateTime(2026, 1, i));
            }

            string destinoHoje = Path.Combine(pasta, $"financas-{DateTime.Today:yyyy-MM-dd}.db");
            File.WriteAllText(destinoHoje, "backup anterior");

            var backup = new BackupService(app.Db.CaminhoBanco, pasta);
            string? resultado = backup.ExecutarBackupDiario();

            Assert.Null(resultado);
            Assert.Equal("backup anterior", File.ReadAllText(destinoHoje));
            // 9 arquivos (8 antigos + hoje) podados para os 7 mais recentes
            Assert.Equal(7, Directory.GetFiles(pasta, "financas-*.db").Length);
        }
        finally
        {
            try { Directory.Delete(pasta, recursive: true); } catch (IOException) { }
        }
    }

    // ══ Rodada 2: mutantes sobreviventes matáveis dos módulos críticos ═════

    // ── CartaoCreditoService: descrições, comentários, limites e LIFO ──────

    [Fact]
    public void Cartao_PagarParcela_DescricaoEComentarioContratuais()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "Curso", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        app.Cartao.PagarProximaParcela(compra.Id, 50_00);

        var lancamento = Assert.Single(app.TransacaoRepo.ListarRecentes(10));
        Assert.Equal("Parcela: Curso", lancamento.Descricao);
        Assert.Equal("", lancamento.Comentario);
    }

    [Fact]
    public void Cartao_EditarEntradaParaZero_RemoveEntradaSemLancar()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId, valorEntradaCentavos: 50_00);
        var compra = Assert.Single(app.Cartao.ListarTodas());
        Assert.Equal(450_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        // entrada 0 não pode virar um pagamento de R$ 0,00 (limite > 0)
        app.Cartao.Salvar(compra.Id, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId, valorEntradaCentavos: 0);

        Assert.Equal(500_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.Null(app.PagamentoRepo.BuscarEntrada(compra.Id));
    }

    [Fact]
    public void Cartao_EditarEntrada_ReRegistraComDescricaoEComentarioContratuais()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId, valorEntradaCentavos: 50_00);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        app.Cartao.Salvar(compra.Id, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId, valorEntradaCentavos: 30_00);

        var entrada = app.PagamentoRepo.BuscarEntrada(compra.Id)!;
        var lancamento = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Id == entrada.TransacaoId);
        Assert.Equal(30_00, lancamento.ValorCentavos);
        Assert.Equal("Entrada: X", lancamento.Descricao);
        Assert.Equal("", lancamento.Comentario);
    }

    [Fact]
    public void Cartao_EditarParcelasPagasAumenta_GeraParcelasComDescricao()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        app.Cartao.Salvar(compra.Id, "X", 100_00, 2, 2, Hoje.AddMonths(1), Database.CarteiraBancoId);

        var parcelas = app.PagamentoRepo.ListarPorCompra(compra.Id).Where(p => p.Tipo == TipoPagamentoCartao.Parcela).ToList();
        Assert.Equal(2, parcelas.Count);
        foreach (var pagamento in parcelas)
        {
            var lancamento = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Id == pagamento.TransacaoId);
            Assert.Equal("Parcela: X", lancamento.Descricao);
            Assert.Equal("", lancamento.Comentario);
        }
    }

    [Fact]
    public void Cartao_EditarParcelasPagasReduz_EstornaTodasLifo()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Cartao.Salvar(null, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());
        app.Cartao.PagarProximaParcela(compra.Id, 50_00);
        app.Cartao.PagarProximaParcela(compra.Id, 50_00);
        Assert.Equal(400_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));

        // reduzir "parcelas pagas" a 0 estorna as DUAS (LIFO), não só a mais recente
        app.Cartao.Salvar(compra.Id, "X", 100_00, 2, 0, Hoje.AddMonths(1), Database.CarteiraBancoId);

        Assert.Equal(500_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
        Assert.DoesNotContain(app.PagamentoRepo.ListarPorCompra(compra.Id), p => p.Tipo == TipoPagamentoCartao.Parcela);
    }

    [Fact]
    public void Cartao_PagarParcela_CarteiraEspecifica_DebitaDela()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 100_00);
        // banco fica com 0: se o pagamento usasse a carteira errada, faltaria saldo
        app.Cartao.Salvar(null, "X", 100_00, 1, 0, Hoje.AddMonths(1), Database.CarteiraDinheiroFisicoId);
        var compra = Assert.Single(app.Cartao.ListarTodas());

        app.Cartao.PagarProximaParcela(compra.Id, 100_00);

        Assert.Equal(0, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));
        Assert.Equal(0, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraBancoId));
    }

    // ── TransacaoService: carteira efetiva, saldo e descrições na edição ────

    [Fact]
    public void Transacao_Atualizar_CarteiraInformada_PreservadaNaTransacao()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 200_00);
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 1000_00);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje);
        var saida = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Saida);

        app.Transacoes.Atualizar(saida.Id, TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje, Database.CarteiraDinheiroFisicoId);

        Assert.Equal(Database.CarteiraDinheiroFisicoId, app.TransacaoRepo.BuscarPorId(saida.Id)!.CarteiraId);
    }

    [Fact]
    public void Transacao_Atualizar_SemCarteiraInformada_MantemCarteiraOriginal()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 200_00);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje, Database.CarteiraDinheiroFisicoId);
        var saida = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Saida);

        app.Transacoes.Atualizar(saida.Id, TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje);

        Assert.Equal(Database.CarteiraDinheiroFisicoId, app.TransacaoRepo.BuscarPorId(saida.Id)!.CarteiraId);
    }

    [Fact]
    public void Transacao_Atualizar_AplicarMeta_DescricaoEComentarioContratuais()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Metas.CriarMeta("Viagem", 1000_00);
        var meta = Assert.Single(app.Metas.ListarTodasMetas());
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 100_00, meta, "", Hoje);
        var lancamento = app.TransacaoRepo.ListarRecentes(10).Single();

        app.Transacoes.Atualizar(lancamento.Id, TipoTransacao.Saida, Categoria.AdicionarMeta, 200_00, meta, " aporte  ", Hoje);

        var atualizado = app.TransacaoRepo.BuscarPorId(lancamento.Id)!;
        Assert.Equal("Aplicação em meta: Viagem", atualizado.Descricao);
        Assert.Equal("aporte", atualizado.Comentario);
        Assert.Equal(200_00, atualizado.ValorCentavos);
    }

    [Fact]
    public void Transacao_Atualizar_ResgateMeta_AtualizaTransacao()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 500_00);
        app.Metas.CriarMeta("Viagem", 1000_00);
        var meta = Assert.Single(app.Metas.ListarTodasMetas());
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.AdicionarMeta, 100_00, meta, "", Hoje);
        app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.RetirarMeta, 50_00, meta, "", Hoje);
        var resgate = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Entrada);

        app.Transacoes.Atualizar(resgate.Id, TipoTransacao.Entrada, Categoria.RetirarMeta, 30_00, meta, "  obs  ", Hoje);

        var atualizado = app.TransacaoRepo.BuscarPorId(resgate.Id)!;
        Assert.Equal("Resgate de meta: Viagem", atualizado.Descricao);
        Assert.Equal("obs", atualizado.Comentario);
        Assert.Equal(30_00, atualizado.ValorCentavos);
    }

    [Fact]
    public void Transacao_Atualizar_EntradaQueDeixariaSaldoNegativo_RecusaPeloCaminhoAtualizar()
    {
        using var app = new TestApp();
        // saldo 0 após entrada+saída; remover a entrada (edição) levaria a negativo
        app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.Salario, 100_00, null, "", Hoje);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje);
        var entrada = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Entrada);

        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Atualizar(entrada.Id, TipoTransacao.Entrada, Categoria.Salario, 100_00, null, "", Hoje));

        Assert.Equal("Operação bloqueada: excluir esta entrada deixaria a carteira com saldo negativo.", ex.Message);
    }

    [Fact]
    public void Transacao_Atualizar_ResgateMeta_ValidaSaldoDaEntradaOriginal()
    {
        using var app = new TestApp();
        // meta com saldo sem passar por transação; resgate de 50 com a carteira zerada
        var meta = new Meta(Guid.NewGuid(), "M", 1000_00, 50_00);
        app.MetaRepo.Inserir(meta);
        app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.RetirarMeta, 50_00, meta, "", Hoje);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 50_00, null, "", Hoje);
        var resgate = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Entrada);

        // remover a entrada original (edição) com saldo 0 deixaria a carteira negativa
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Atualizar(resgate.Id, TipoTransacao.Entrada, Categoria.RetirarMeta, 30_00, meta, "", Hoje));
        Assert.Equal("Operação bloqueada: excluir esta entrada deixaria a carteira com saldo negativo.", ex.Message);
    }

    [Fact]
    public void Transacao_Atualizar_EntradaParaSaida_UsaSinalCorretoDoSaldo()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
        app.Transacoes.Registrar(TipoTransacao.Entrada, Categoria.Salario, 100_00, null, "", Hoje);
        var entrada = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Entrada);

        // ao reclassificar a entrada como saída na mesma carteira, o saldo "sem a
        // original" é 200-100=100; atualizar para 150 precisa ser recusado
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Atualizar(entrada.Id, TipoTransacao.Saida, Categoria.Alimentacao, 150_00, null, "", Hoje));
        Assert.Equal("Saldo insuficiente", ex.Message);
    }

    [Fact]
    public void Transacao_Atualizar_CarteiraOrigemDiferente_NaoAjustaSaldoPelaOriginal()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 100_00);
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 1000_00);
        app.Transacoes.Registrar(TipoTransacao.Saida, Categoria.Alimentacao, 100_00, null, "", Hoje, Database.CarteiraDinheiroFisicoId);
        var saida = app.TransacaoRepo.ListarRecentes(10).Single(t => t.Tipo == TipoTransacao.Saida);

        // destino (banco, saldo 1000) != origem da original (dinheiro): o saldo não
        // é ajustado pelo valor da original; 1050 > 1000 precisa ser recusado
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Atualizar(saida.Id, TipoTransacao.Saida, Categoria.Alimentacao, 1050_00, null, "", Hoje, Database.CarteiraBancoId));
        Assert.Equal("Saldo insuficiente", ex.Message);
    }

    // ── Carteira / PagamentoPessoal / Meta / modelos / repositórios ─────────

    [Fact]
    public void Carteira_TransferirComentarioComEspacos_EhTrimado()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);

        app.Carteiras.Transferir(Database.CarteiraBancoId, Database.CarteiraDinheiroFisicoId, 10_00, Hoje, "  guarda  ");

        using var leitura = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={app.Db.CaminhoBanco};Mode=ReadOnly;Pooling=false");
        leitura.Open();
        using var comando = leitura.CreateCommand();
        comando.CommandText = "SELECT comentario FROM transferencia_carteira";
        Assert.Equal("guarda", (string)comando.ExecuteScalar()!);
    }

    [Fact]
    public void PagamentoPessoalService_EditarAtualizaNaoDuplica()
    {
        using var app = new TestApp();
        app.PagamentosPessoais.Salvar(null, "A", 100_00, Hoje, true, "");
        var pagamento = Assert.Single(app.PagamentosPessoais.ListarTodas());

        app.PagamentosPessoais.Salvar(pagamento.Id, "B", 200_00, Hoje, true, "");

        var unico = Assert.Single(app.PagamentosPessoais.ListarTodas());
        Assert.Equal(pagamento.Id, unico.Id);
        Assert.Equal("B", unico.Nome);
        Assert.Equal(200_00, unico.ValorCentavos);
    }

    [Fact]
    public void Meta_RetirarNegativo_RetornaZeroSemAlterar()
    {
        var meta = new Meta("X", 100_00);
        meta.Adicionar(50_00);
        Assert.Equal(0, meta.Retirar(-5));
        Assert.Equal(50_00, meta.AtualCentavos);
    }

    [Fact]
    public void Compra_VariasRestantes_ParcelaAtualEhAPadrao()
    {
        var compra = new CompraCartaoCredito(Guid.NewGuid(), "X", 100_00, 3, Hoje);
        Assert.Equal(3, compra.ParcelasRestantes);
        Assert.Equal(compra.ValorParcelaCentavos, compra.ValorParcelaAtualCentavos);
    }

    [Fact]
    public void Emprestimo_CarteiraEspecifica_PersistidaELida()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraDinheiroFisicoId, 500_00);

        app.Emprestimos.Salvar(null, TipoEmprestimo.Emprestei, "Ana", 100_00, Hoje, Database.CarteiraDinheiroFisicoId);

        var emprestimo = Assert.Single(app.Emprestimos.ListarTodas());
        Assert.Equal(Database.CarteiraDinheiroFisicoId, emprestimo.CarteiraId);
        Assert.Equal(400_00, app.Carteiras.CalcularSaldoCarteiraCentavos(Database.CarteiraDinheiroFisicoId));
    }

    [Fact]
    public void MetaRepository_AlvoNulo_PersisteENulo()
    {
        using var app = new TestApp();
        var meta = new Meta(Guid.NewGuid(), "Sem alvo", null, 0);
        app.MetaRepo.Inserir(meta);

        var lida = app.MetaRepo.BuscarPorId(meta.Id);
        Assert.NotNull(lida);
        Assert.Null(lida!.AlvoCentavos);
    }

    [Fact]
    public void Carteira_SaldoDeCarteiraInexistente_EhZero()
    {
        using var app = new TestApp();
        Assert.Equal(0, app.Carteiras.CalcularSaldoCarteiraCentavos(Guid.NewGuid()));
    }

    [Fact]
    public void Carteira_AtualizarSaldoInicialCarteiraInexistente_Recusa()
    {
        using var app = new TestApp();
        var ex = Assert.Throws<ArgumentException>(() => app.Carteiras.AtualizarSaldoInicial(Guid.NewGuid(), 100));
        Assert.Equal("Carteira não encontrada", ex.Message);
    }

    [Fact]
    public void Carteira_TransferirOrigemInexistente_Recusa()
    {
        using var app = new TestApp();
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Carteiras.Transferir(Guid.NewGuid(), Database.CarteiraDinheiroFisicoId, 10_00, Hoje, ""));
        Assert.Equal("Carteira de origem não encontrada", ex.Message);
    }

    [Fact]
    public void Carteira_TransferirDestinoInexistente_Recusa()
    {
        using var app = new TestApp();
        app.Carteiras.AtualizarSaldoInicial(Database.CarteiraBancoId, 100_00);
        var ex = Assert.Throws<ArgumentException>(() =>
            app.Carteiras.Transferir(Database.CarteiraBancoId, Guid.NewGuid(), 10_00, Hoje, ""));
        Assert.Equal("Carteira de destino não encontrada", ex.Message);
    }

    // ══ Rodada 3: sobreviventes matáveis de TransacaoRepository/TransacaoService ══

    [Fact]
    public void TransacaoRepo_BuscarPorIdInexistente_RetornaNulo()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "X", "", 10_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));

        Assert.Null(app.TransacaoRepo.BuscarPorId(Guid.NewGuid()));
    }

    [Fact]
    public void TransacaoRepo_FiltroTipo_ExcluiOutroTipo()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Entrada", "", 100_00, TipoTransacao.Entrada, Hoje, null, Categoria.Salario, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Saida", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));

        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("", TipoTransacao.Saida, null, null, null));

        var unica = Assert.Single(resultado);
        Assert.Equal(TipoTransacao.Saida, unica.Tipo);
    }

    [Fact]
    public void TransacaoRepo_FiltroCategoria_ExcluiOutraCategoria()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Aluguel", "", 80_00, TipoTransacao.Saida, Hoje, null, Categoria.Aluguel, Database.CarteiraBancoId));

        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("", null, Categoria.Alimentacao, null, null));

        var unica = Assert.Single(resultado);
        Assert.Equal(Categoria.Alimentacao, unica.Categoria);
    }

    [Fact]
    public void TransacaoRepo_FiltroDataFim_ExcluiPosteriores()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Antes", "", 10_00, TipoTransacao.Saida, new DateOnly(2026, 12, 1), null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Depois", "", 20_00, TipoTransacao.Saida, new DateOnly(2026, 12, 20), null, Categoria.Alimentacao, Database.CarteiraBancoId));

        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("", null, null, null, new DateOnly(2026, 12, 10)));

        var unica = Assert.Single(resultado);
        Assert.Equal("Antes", unica.Descricao);
    }

    [Fact]
    public void TransacaoRepo_ListarPorFiltro_OrdenaPorDataDesc()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Antiga", "", 10_00, TipoTransacao.Saida, new DateOnly(2026, 12, 1), null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Nova", "", 20_00, TipoTransacao.Saida, new DateOnly(2026, 12, 20), null, Categoria.Alimentacao, Database.CarteiraBancoId));

        var resultado = app.TransacaoRepo.ListarPorFiltro(TransacaoFiltro.Vazio);

        Assert.Equal(new[] { "Nova", "Antiga" }, resultado.Select(t => t.Descricao));
    }

    [Fact]
    public void TransacaoRepo_ListarTodas_OrdenaPorDataDesc()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Antiga", "", 10_00, TipoTransacao.Saida, new DateOnly(2026, 12, 1), null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Nova", "", 20_00, TipoTransacao.Saida, new DateOnly(2026, 12, 20), null, Categoria.Alimentacao, Database.CarteiraBancoId));

        var resultado = app.TransacaoRepo.ListarTodas();

        Assert.Equal(new[] { "Nova", "Antiga" }, resultado.Select(t => t.Descricao));
    }

    [Fact]
    public void TransacaoRepo_FiltroVazio_TemBuscaVaziaERetornaTodas()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Salario", "", 100_00, TipoTransacao.Entrada, Hoje, null, Categoria.Salario, Database.CarteiraBancoId));

        Assert.Equal("", TransacaoFiltro.Vazio.Busca);
        Assert.Equal(2, app.TransacaoRepo.ListarPorFiltro(TransacaoFiltro.Vazio).Count);
    }

    [Fact]
    public void TransacaoRepo_BuscaTexta_FiltraPorTermo()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado da semana", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Salario", "", 100_00, TipoTransacao.Entrada, Hoje, null, Categoria.Salario, Database.CarteiraBancoId));

        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("mercado", null, null, null, null));

        var unica = Assert.Single(resultado);
        Assert.Equal("Mercado da semana", unica.Descricao);
    }

    [Fact]
    public void TransacaoRepo_BuscaMultiTermo_ExigeTodosOsTermos()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado da semana", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado limpo", "", 60_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Salario", "", 100_00, TipoTransacao.Entrada, Hoje, null, Categoria.Salario, Database.CarteiraBancoId));

        // dois termos → consulta FTS "mercado* AND semana*": só a linha com ambos
        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("mercado semana", null, null, null, null));

        var unica = Assert.Single(resultado);
        Assert.Equal("Mercado da semana", unica.Descricao);
    }

    [Fact]
    public void TransacaoRepo_BuscaMultiTermoOrdemInvertida_ExigeTodosOsTermos()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado da semana", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado limpo", "", 60_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Salario", "", 100_00, TipoTransacao.Entrada, Hoje, null, Categoria.Salario, Database.CarteiraBancoId));

        // ordem invertida ("semana mercado"): o termo do laço vem por último, então
        // remover o `partes.Add` do laço faria a consulta cair só no termo final
        // ("mercado*") e devolveria também "Mercado limpo".
        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("semana mercado", null, null, null, null));

        var unica = Assert.Single(resultado);
        Assert.Equal("Mercado da semana", unica.Descricao);
    }

    [Fact]
    public void TransacaoRepo_BuscaPorPrefixo_CasaComecoDaPalavra()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado da semana", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Salario", "", 100_00, TipoTransacao.Entrada, Hoje, null, Categoria.Salario, Database.CarteiraBancoId));

        // "merca" é prefixo: a consulta vira "merca*" e casa "Mercado"
        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("merca", null, null, null, null));

        var unica = Assert.Single(resultado);
        Assert.Equal("Mercado da semana", unica.Descricao);
    }

    [Fact]
    public void TransacaoRepo_BuscaMultiTermoComPrefixoNoPrimeiroTermo()
    {
        using var app = new TestApp();
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado da semana", "", 50_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Mercado limpo", "", 60_00, TipoTransacao.Saida, Hoje, null, Categoria.Alimentacao, Database.CarteiraBancoId));
        app.TransacaoRepo.Inserir(new Transacao(Guid.NewGuid(), "Salario", "", 100_00, TipoTransacao.Entrada, Hoje, null, Categoria.Salario, Database.CarteiraBancoId));

        // prefixo no termo do laço ("merca") + segundo termo: a estrela do `partes.Add`
        // do laço é necessária; sem ela a consulta vira "merca AND semana*" e o termo
        // exato "merca" não casa "Mercado", devolvendo vazio.
        var resultado = app.TransacaoRepo.ListarPorFiltro(new TransacaoFiltro("merca semana", null, null, null, null));

        var unica = Assert.Single(resultado);
        Assert.Equal("Mercado da semana", unica.Descricao);
    }

    [Fact]
    public void Transacao_Atualizar_AplicacaoComMetaNoAlvo_Recusa()
    {
        using var app = new TestApp();
        // meta já no alvo (150 > 100) e uma aplicação de 50 vinculada; ao reverter a
        // aplicação a meta volta a 100 (no alvo) → permitido 0 → "Meta já alcançada"
        var meta = new Meta(Guid.NewGuid(), "M", 100_00, 150_00);
        app.MetaRepo.Inserir(meta);
        var aplicacao = new Transacao(Guid.NewGuid(), "aplic", "", 50_00, TipoTransacao.Saida, Hoje, meta.Id, Categoria.AdicionarMeta, Database.CarteiraBancoId);
        app.TransacaoRepo.Inserir(aplicacao);

        var ex = Assert.Throws<ArgumentException>(() =>
            app.Transacoes.Atualizar(aplicacao.Id, TipoTransacao.Saida, Categoria.AdicionarMeta, 10_00, meta, "", Hoje));

        Assert.Equal("Meta já alcançada", ex.Message);
    }

    [Fact]
    public void PlatformPaths_PerfilAusente_MensagemExata()
    {
        var ex = Assert.Throws<InvalidOperationException>(() => PlatformPaths.ResolveDirectory(
            isWindows: false, applicationData: null, xdgHome: null, userProfile: null, unixFallback: ".config"));
        Assert.Equal("Perfil do usuário não encontrado", ex.Message);
    }
}
