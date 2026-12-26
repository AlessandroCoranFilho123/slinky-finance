using Microsoft.Data.Sqlite;
using SlinkyFinance.Models;

namespace SlinkyFinance.Data;

public sealed class PagamentoPessoalRepository(Database db) : RepositoryBase(db)
{
    private const string Colunas = "id, nome, valor_centavos, proximo_vencimento, ativo, comentario";

    public void Inserir(PagamentoPessoal pagamento)
    {
        using var comando = Comando("""
            INSERT INTO pagamento_pessoal (id, nome, valor_centavos, proximo_vencimento, ativo, comentario)
            VALUES ($id, $nome, $valor, $vencimento, $ativo, $comentario)
            """);
        PreencherParametros(comando, pagamento);
        comando.ExecuteNonQuery();
    }

    public void Atualizar(PagamentoPessoal pagamento)
    {
        using var comando = Comando("""
            UPDATE pagamento_pessoal
            SET nome = $nome, valor_centavos = $valor, proximo_vencimento = $vencimento,
                ativo = $ativo, comentario = $comentario
            WHERE id = $id
            """);
        PreencherParametros(comando, pagamento);
        comando.ExecuteNonQuery();
    }

    public void Deletar(Guid id)
    {
        using var comando = Comando("DELETE FROM pagamento_pessoal WHERE id = $id");
        comando.Parameters.AddWithValue("$id", id.ToString());
        comando.ExecuteNonQuery();
    }

    public PagamentoPessoal? BuscarPorId(Guid id)
    {
        using var comando = Comando($"SELECT {Colunas} FROM pagamento_pessoal WHERE id = $id");
        comando.Parameters.AddWithValue("$id", id.ToString());
        using var reader = comando.ExecuteReader();
        return reader.Read() ? Ler(reader) : null;
    }

    public List<PagamentoPessoal> ListarTodas()
    {
        var lista = new List<PagamentoPessoal>();
        using var comando = Comando($"SELECT {Colunas} FROM pagamento_pessoal ORDER BY proximo_vencimento");
        using var reader = comando.ExecuteReader();
        while (reader.Read())
        {
            lista.Add(Ler(reader));
        }

        return lista;
    }

    private static void PreencherParametros(SqliteCommand comando, PagamentoPessoal pagamento)
    {
        comando.Parameters.AddWithValue("$id", pagamento.Id.ToString());
        comando.Parameters.AddWithValue("$nome", pagamento.Nome);
        comando.Parameters.AddWithValue("$valor", pagamento.ValorCentavos);
        comando.Parameters.AddWithValue("$vencimento", pagamento.ProximoVencimento);
        comando.Parameters.AddWithValue("$ativo", pagamento.Ativo ? 1 : 0);
        comando.Parameters.AddWithValue("$comentario", pagamento.Comentario ?? string.Empty);
    }

    private static PagamentoPessoal Ler(SqliteDataReader reader)
    {
        return new PagamentoPessoal(
            reader.GetGuid(0),
            reader.GetString(1),
            reader.GetInt64(2),
            reader.GetFieldValue<DateOnly>(3),
            reader.GetInt64(4) != 0,
            reader.IsDBNull(5) ? string.Empty : reader.GetString(5));
    }
}
