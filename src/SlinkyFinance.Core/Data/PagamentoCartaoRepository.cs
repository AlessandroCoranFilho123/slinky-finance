using Microsoft.Data.Sqlite;
using SlinkyFinance.Models;

namespace SlinkyFinance.Data;

public sealed class PagamentoCartaoRepository(Database db) : RepositoryBase(db)
{
    private const string Colunas = "id, compra_id, valor_centavos, data, transacao_id, tipo";

    public void Inserir(PagamentoCartao pagamento)
    {
        using var comando = Comando("""
            INSERT INTO cartao_pagamento (id, compra_id, valor_centavos, data, transacao_id, tipo)
            VALUES ($id, $compraId, $valor, $data, $transacaoId, $tipo)
            """);
        PreencherParametros(comando, pagamento);
        comando.ExecuteNonQuery();
    }

    public void Deletar(Guid id)
    {
        using var comando = Comando("DELETE FROM cartao_pagamento WHERE id = $id");
        comando.Parameters.AddWithValue("$id", id.ToString());
        comando.ExecuteNonQuery();
    }

    public List<PagamentoCartao> ListarPorCompra(Guid compraId)
    {
        var lista = new List<PagamentoCartao>();
        using var comando = Comando($"SELECT {Colunas} FROM cartao_pagamento WHERE compra_id = $compraId ORDER BY data, rowid");
        comando.Parameters.AddWithValue("$compraId", compraId.ToString());
        using var reader = comando.ExecuteReader();
        while (reader.Read())
        {
            lista.Add(Ler(reader));
        }

        return lista;
    }

    public List<PagamentoCartao> ListarTodas()
    {
        var lista = new List<PagamentoCartao>();
        using var comando = Comando($"SELECT {Colunas} FROM cartao_pagamento");
        using var reader = comando.ExecuteReader();
        while (reader.Read())
        {
            lista.Add(Ler(reader));
        }

        return lista;
    }

    /// <summary>Pagamento de entrada de uma compra (null se não houver).</summary>
    public PagamentoCartao? BuscarEntrada(Guid compraId) =>
        ListarPorCompra(compraId).FirstOrDefault(p => p.Tipo == TipoPagamentoCartao.Entrada);

    /// <summary>Soma dos pagamentos de parcela já registrados (rastreio de quitação real).</summary>
    public long CalcularTotalPagoEmParcelas(Guid compraId) =>
        ListarPorCompra(compraId)
            .Where(p => p.Tipo == TipoPagamentoCartao.Parcela)
            .Sum(p => p.ValorCentavos);

    private static void PreencherParametros(SqliteCommand comando, PagamentoCartao pagamento)
    {
        comando.Parameters.AddWithValue("$id", pagamento.Id.ToString());
        comando.Parameters.AddWithValue("$compraId", pagamento.CompraId.ToString());
        comando.Parameters.AddWithValue("$valor", pagamento.ValorCentavos);
        comando.Parameters.AddWithValue("$data", pagamento.Data);
        comando.Parameters.AddWithValue("$transacaoId", pagamento.TransacaoId.ToString());
        comando.Parameters.AddWithValue("$tipo", pagamento.Tipo.ToString());
    }

    private static PagamentoCartao Ler(SqliteDataReader reader)
    {
        return new PagamentoCartao(
            reader.GetGuid(0),
            reader.GetGuid(1),
            reader.GetInt64(2),
            reader.GetFieldValue<DateOnly>(3),
            reader.GetGuid(4),
            Enum.Parse<TipoPagamentoCartao>(reader.GetString(5)));
    }
}
