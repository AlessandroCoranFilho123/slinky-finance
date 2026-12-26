using SlinkyFinance.Data;
using SlinkyFinance.Models;

namespace SlinkyFinance.Services;

/// <summary>
/// Regras de registro, atualização e exclusão de transações, incluindo o
/// fluxo especial das categorias Aplicar/Resgatar meta. Todas as operações que
/// combinam mais de um comando SQL são executadas atomicamente.
/// O banco é a fonte da verdade: instâncias de Meta vindas da UI são recarregadas
/// antes de qualquer uso (SF-004).
/// </summary>
public sealed class TransacaoService(
    Database db,
    TransacaoRepository transacaoRepository,
    MetaRepository metaRepository,
    CarteiraService carteiraService,
    VinculoMovimentacaoRepository vinculoRepository)
{
    public void Registrar(
        TipoTransacao tipo,
        Categoria categoria,
        long valorCentavos,
        Meta? meta,
        string comentario,
        DateOnly data,
        Guid? carteiraId = null)
    {
        if (valorCentavos <= 0)
        {
            throw new ArgumentException("Valores devem ser positivos");
        }

        if (!categoria.EhValidaPara(tipo))
        {
            throw new ArgumentException("Categoria incompatível com o tipo de transação");
        }

        Guid carteiraEfetiva = carteiraId ?? carteiraService.CarteiraPadraoId();

        if (categoria == Categoria.AdicionarMeta)
        {
            ArgumentNullException.ThrowIfNull(meta);
            db.EmTransacao(() => RegistrarAplicacaoMeta(meta.Id, valorCentavos, comentario, data, carteiraEfetiva));
            return;
        }

        if (categoria == Categoria.RetirarMeta)
        {
            ArgumentNullException.ThrowIfNull(meta);
            db.EmTransacao(() => RegistrarResgateMeta(meta.Id, valorCentavos, comentario, data, carteiraEfetiva));
            return;
        }

        ValidarSaldoSuficienteParaSaida(tipo, valorCentavos, carteiraEfetiva);

        transacaoRepository.Inserir(new Transacao(
            Guid.NewGuid(),
            categoria.NomeExibicao(),
            comentario?.Trim() ?? string.Empty,
            valorCentavos,
            tipo,
            data,
            null,
            categoria,
            carteiraEfetiva));
    }

    /// <summary>Atualiza preservando o ID original; falha de validação não altera nada (rollback).</summary>
    public void Atualizar(
        Guid idOriginal,
        TipoTransacao tipo,
        Categoria categoria,
        long valorCentavos,
        Meta? meta,
        string comentario,
        DateOnly data,
        Guid? carteiraId = null)
    {
        if (valorCentavos <= 0)
        {
            throw new ArgumentException("Valores devem ser positivos");
        }

        if (!categoria.EhValidaPara(tipo))
        {
            throw new ArgumentException("Categoria incompatível com o tipo de transação");
        }

        if (categoria is Categoria.AdicionarMeta or Categoria.RetirarMeta)
        {
            ArgumentNullException.ThrowIfNull(meta);
        }

        Transacao original = transacaoRepository.BuscarPorId(idOriginal)
            ?? throw new ArgumentException("Transação original não encontrada");

        Guid carteiraEfetiva = carteiraId ?? original.CarteiraId ?? Database.CarteiraBancoId;

        db.EmTransacao(() =>
        {
            // A movimentação é ATUALIZADA NO LUGAR (nunca delete+insert): isso preserva
            // a linha e o vínculo transacao_id de compra de cartão/empréstimo (SF-022;
            // a FK ON DELETE SET NULL/RESTRICT garante integridade — ver MigrarParaVersao1).
            // Reverter a meta antes de validar o saldo evita contar a mesma
            // movimentação duas vezes. Falha aqui derruba a transação inteira.
            ReverterEfeitoDeMeta(original);

            if (categoria == Categoria.AdicionarMeta)
            {
                Meta metaAlvo = RecarregarMeta(meta!.Id);
                long permitido = Math.Min(valorCentavos, metaAlvo.RestanteParaAlvo);
                if (permitido <= 0)
                {
                    throw new ArgumentException("Meta já alcançada");
                }

                ValidarSaldoAtualizacao(original, TipoTransacao.Saida, permitido, carteiraEfetiva);
                metaAlvo.Adicionar(permitido);
                metaRepository.Atualizar(metaAlvo);

                transacaoRepository.Atualizar(new Transacao(
                    idOriginal,
                    $"Aplicação em meta: {metaAlvo.Nome}",
                    comentario?.Trim() ?? string.Empty,
                    permitido,
                    TipoTransacao.Saida,
                    data,
                    metaAlvo.Id,
                    Categoria.AdicionarMeta,
                    carteiraEfetiva));
                return;
            }

            if (categoria == Categoria.RetirarMeta)
            {
                Meta metaAlvo = RecarregarMeta(meta!.Id);
                long retirado = metaAlvo.Retirar(valorCentavos);
                if (retirado <= 0)
                {
                    throw new ArgumentException("Valor deve ser maior que 0");
                }

                ValidarSaldoAtualizacao(original, TipoTransacao.Entrada, retirado, carteiraEfetiva);
                metaRepository.Atualizar(metaAlvo);

                transacaoRepository.Atualizar(new Transacao(
                    idOriginal,
                    $"Resgate de meta: {metaAlvo.Nome}",
                    comentario?.Trim() ?? string.Empty,
                    retirado,
                    TipoTransacao.Entrada,
                    data,
                    metaAlvo.Id,
                    Categoria.RetirarMeta,
                    carteiraEfetiva));
                return;
            }

            ValidarSaldoAtualizacao(original, tipo, valorCentavos, carteiraEfetiva);

            transacaoRepository.Atualizar(new Transacao(
                idOriginal,
                categoria.NomeExibicao(),
                comentario?.Trim() ?? string.Empty,
                valorCentavos,
                tipo,
                data,
                null,
                categoria,
                carteiraEfetiva));
        });
    }

    /// <summary>Exclui uma transação. Recusa-se quando a movimentação pertence a
    /// uma compra no cartão, a um pagamento de parcela ou a um empréstimo — o
    /// estorno correto nesses casos é o fluxo da entidade de origem (tela de
    /// Cartões/Empréstimos), que reverte tudo de forma consistente.</summary>
    public void ExcluirTransacao(Guid transacaoId, Categoria? categoria = null)
    {
        Transacao? t = transacaoRepository.BuscarPorId(transacaoId);
        if (t is null)
        {
            return;
        }

        string? vinculo = vinculoRepository.DescreverVinculo(transacaoId);
        if (vinculo is not null)
        {
            throw new ArgumentException(
                $"Esta movimentação pertence a {vinculo}. Exclua o lançamento pela tela correspondente — a exclusão direta quebraria o vínculo com a origem.");
        }

        db.EmTransacao(() => ExcluirTransacaoInterna(t, categoria));
    }

    /// <summary>Exclui uma movimentação VINCULADA a uma entidade de origem. Uso
    /// interno dos serviços de cartão/empréstimo/estorno — pula apenas a guarda de
    /// vínculo, mantendo toda a lógica de reversão (meta, saldo, rollback).</summary>
    internal void ExcluirTransacaoVinculada(Guid transacaoId, Categoria? categoria = null)
    {
        Transacao? t = transacaoRepository.BuscarPorId(transacaoId);
        if (t is null)
        {
            return;
        }

        db.EmTransacao(() => ExcluirTransacaoInterna(t, categoria));
    }

    public List<Transacao> ListarRecentes(int limite) => transacaoRepository.ListarRecentes(limite);

    public List<Transacao> ListarPorFiltro(TransacaoFiltro filtro) => transacaoRepository.ListarPorFiltro(filtro);

    public long CalcularReceitasMes(DateOnly primeiroDiaDoMes) =>
        transacaoRepository.CalcularTotalPorTipoEMes(TipoTransacao.Entrada, primeiroDiaDoMes);

    public long CalcularDespesasMes(DateOnly primeiroDiaDoMes) =>
        transacaoRepository.CalcularTotalPorTipoEMes(TipoTransacao.Saida, primeiroDiaDoMes);

    /// <summary>Recarrega a meta do banco: instâncias vindas da UI podem estar obsoletas (SF-004).</summary>
    private Meta RecarregarMeta(Guid metaId) =>
        metaRepository.BuscarPorId(metaId)
        ?? throw new ArgumentException("Meta não encontrada");

    private void RegistrarAplicacaoMeta(Guid metaId, long valorCentavos, string? comentario, DateOnly data, Guid carteiraId)
    {
        Meta meta = RecarregarMeta(metaId);

        long permitido = Math.Min(valorCentavos, meta.RestanteParaAlvo);
        if (permitido <= 0)
        {
            throw new ArgumentException("Meta já alcançada");
        }

        ValidarSaldoSuficienteParaSaida(TipoTransacao.Saida, permitido, carteiraId);

        meta.Adicionar(permitido);
        metaRepository.Atualizar(meta);

        transacaoRepository.Inserir(new Transacao(
            Guid.NewGuid(),
            $"Aplicação em meta: {meta.Nome}",
            comentario?.Trim() ?? string.Empty,
            permitido,
            TipoTransacao.Saida,
            data,
            meta.Id,
            Categoria.AdicionarMeta,
            carteiraId));
    }

    private void RegistrarResgateMeta(Guid metaId, long valorCentavos, string? comentario, DateOnly data, Guid carteiraId)
    {
        Meta meta = RecarregarMeta(metaId);

        long retirado = meta.Retirar(valorCentavos);
        if (retirado <= 0)
        {
            throw new ArgumentException("Valor deve ser maior que 0");
        }

        metaRepository.Atualizar(meta);

        transacaoRepository.Inserir(new Transacao(
            Guid.NewGuid(),
            $"Resgate de meta: {meta.Nome}",
            comentario?.Trim() ?? string.Empty,
            retirado,
            TipoTransacao.Entrada,
            data,
            meta.Id,
            Categoria.RetirarMeta,
            carteiraId));
    }

    private void ExcluirTransacaoInterna(Transacao t, Categoria? categoriaArgumento = null)
    {
        ReverterEfeitoDeMeta(t, categoriaArgumento);

        transacaoRepository.Excluir(t.Id);

        // Nenhuma operação pode deixar carteira com saldo negativo (SF-005/D-04):
        // remover uma entrada reduz o saldo da carteira de origem.
        if (t.Tipo == TipoTransacao.Entrada && t.CarteiraId is not null
            && carteiraService.CalcularSaldoCarteiraCentavos(t.CarteiraId.Value) < 0)
        {
            throw new ArgumentException("Operação bloqueada: excluir esta entrada deixaria a carteira com saldo negativo.");
        }
    }

    /// <summary>Reverte (ou refaz) o efeito da movimentação sobre a meta vinculada.
    /// Chamado antes de qualquer alteração/remoção da linha — a meta guardada no
    /// banco é a fonte da verdade (SF-004).</summary>
    private void ReverterEfeitoDeMeta(Transacao t, Categoria? categoriaArgumento = null)
    {
        Categoria? categoriaEfetiva = t.Categoria ?? categoriaArgumento;

        if (t.MetaId is null || categoriaEfetiva is not (Categoria.AdicionarMeta or Categoria.RetirarMeta))
        {
            return;
        }

        Meta meta = RecarregarMeta(t.MetaId.Value);

        if (categoriaEfetiva == Categoria.AdicionarMeta)
        {
            // A reversão precisa devolver o valor integral à meta; se parte já
            // foi resgatada, excluir criaria dinheiro do nada (SF-006/D-05).
            if (meta.AtualCentavos < t.ValorCentavos)
            {
                throw new ArgumentException(
                    "Não é possível excluir: parte deste valor já foi resgatado da meta. Exclua primeiro os resgates mais recentes.");
            }

            meta.Retirar(t.ValorCentavos);
        }
        else
        {
            meta.Adicionar(t.ValorCentavos);
        }

        metaRepository.Atualizar(meta);
    }

    /// <summary>Saldo "sem" a movimentação original na carteira destino — base das
    /// validações de saída/edição.</summary>
    private long SaldoSemOriginal(Transacao original, Guid carteiraDestino)
    {
        Guid carteiraOrigem = original.CarteiraId ?? Database.CarteiraBancoId;
        long saldo = carteiraService.CalcularSaldoCarteiraCentavos(carteiraDestino);
        if (carteiraOrigem == carteiraDestino)
        {
            saldo += original.Tipo == TipoTransacao.Entrada ? -original.ValorCentavos : original.ValorCentavos;
        }

        return saldo;
    }

    /// <summary>Validações de saldo para atualizar uma transação existente:
    /// (1) remover a original não pode criar saldo negativo na carteira de origem;
    /// (2) a nova saída cabe no saldo SEM a original (quando a carteira é a mesma).</summary>
    private void ValidarSaldoAtualizacao(Transacao original, TipoTransacao tipo, long valorCentavos, Guid carteiraDestino)
    {
        // (1) remover uma entrada nunca pode deixar a origem negativa
        if (original.Tipo == TipoTransacao.Entrada && original.CarteiraId is not null
            && carteiraService.CalcularSaldoCarteiraCentavos(original.CarteiraId.Value) - original.ValorCentavos < 0)
        {
            throw new ArgumentException("Operação bloqueada: excluir esta entrada deixaria a carteira com saldo negativo.");
        }

        if (tipo != TipoTransacao.Saida)
        {
            return;
        }

        // (2) a nova saída cabe no saldo desconsiderando a original (mesma carteira)
        long saldo = SaldoSemOriginal(original, carteiraDestino);
        if (valorCentavos > saldo)
        {
            throw new ArgumentException("Saldo insuficiente");
        }
    }

    private void ValidarSaldoSuficienteParaSaida(TipoTransacao tipo, long valorCentavos, Guid carteiraId)
    {
        if (tipo != TipoTransacao.Saida)
        {
            return;
        }

        long saldo = carteiraService.CalcularSaldoCarteiraCentavos(carteiraId);
        if (valorCentavos > saldo)
        {
            throw new ArgumentException("Saldo insuficiente");
        }
    }
}
