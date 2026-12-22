using Microsoft.Data.Sqlite;

namespace SlinkyFinance.Data;

/// <summary>
/// Integridade referencial entre a movimentação (transacao) e as entidades que a
/// geram (pagamento do cartão, empréstimo, compra legada). O vínculo transacao_id
/// é garantido no banco apenas para cartao_pagamento; para os demais é mantido
/// pela aplicação — esta consulta é a guarda que impede exclusão solta da
/// movimentação, que deixaria a origem órfã e os saldos inconsistentes.
/// </summary>
public sealed class VinculoMovimentacaoRepository(Database db) : RepositoryBase(db)
{
    /// <summary>Descreve o vínculo ativo da transação, ou null se não houver.</summary>
    public string? DescreverVinculo(Guid transacaoId)
    {
        string id = transacaoId.ToString();

        if (Existe("SELECT 1 FROM cartao_pagamento WHERE transacao_id = $id", id))
        {
            return "um pagamento de cartão (entrada ou parcela)";
        }

        if (Existe("SELECT 1 FROM emprestimo WHERE transacao_id = $id", id))
        {
            return "um empréstimo";
        }

        if (Existe("SELECT 1 FROM compra_cartao_credito WHERE transacao_id = $id", id))
        {
            return "uma compra no cartão (lançamento do valor total)";
        }

        return null;
    }

    private bool Existe(string sql, string parametroId)
    {
        using var comando = Comando(sql);
        comando.Parameters.AddWithValue("$id", parametroId);
        return comando.ExecuteScalar() is not null;
    }
}
