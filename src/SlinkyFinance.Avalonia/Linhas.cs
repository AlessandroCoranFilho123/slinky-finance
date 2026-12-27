using Avalonia.Media;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

/// <summary>
/// Linhas de lista (modelos de exibição já formatados para as visões), equivalentes ao
/// <c>Views/Linhas.cs</c> WPF. Ícones são resolvidos via <see cref="Icones"/> (tingidos
/// pelo tema ativo) e cores via <see cref="Icones.BrushDeRecurso"/>. As views são recriadas
/// na troca de tema, então as cores capturadas aqui acompanham o tema corrente.
/// </summary>
public sealed class LinhaTransacao
{
    public LinhaTransacao(Transacao transacao, string nomeCarteira)
    {
        Transacao = transacao;
        Icone = Icones.DeCategoria(transacao.Categoria, transacao.Tipo);
        Titulo = transacao.Descricao;
        Subtitulo = Formatacao.Data(transacao.Data)
            + (string.IsNullOrWhiteSpace(transacao.Comentario) ? "" : "  · " + transacao.Comentario)
            + (nomeCarteira.Length > 0 ? "  ·  " + nomeCarteira : "");
        Valor = Formatacao.MoedaComSinal(transacao.ValorCentavos, transacao.Tipo == TipoTransacao.Entrada);
        CorValor = Icones.BrushDeRecurso(transacao.Tipo == TipoTransacao.Entrada ? "BrushEntrada" : "BrushSaida");
    }

    public Transacao Transacao { get; }
    public IImage? Icone { get; }
    public string Titulo { get; }
    public string Subtitulo { get; }
    public string Valor { get; }
    public IBrush CorValor { get; }
}

public sealed class LinhaMeta
{
    public LinhaMeta(Meta meta)
    {
        Meta = meta;
        Nome = meta.Nome;
        TextoValores = meta.SemAlvo
            ? $"Acumulado: {Formatacao.Moeda(meta.AtualCentavos)}"
            : $"{Formatacao.Moeda(meta.AtualCentavos)} de {Formatacao.Moeda(meta.AlvoCentavos!.Value)}";
        Percentual = meta.SemAlvo ? "" : $"{Math.Round(meta.Progresso * 100)}%";
        Progresso = meta.Progresso;
        CorProgresso = CorDeProgresso(meta);
    }

    public Meta Meta { get; }
    public string Nome { get; }
    public string TextoValores { get; }
    public string Percentual { get; }
    public double Progresso { get; }
    public IBrush CorProgresso { get; }

    private static IBrush CorDeProgresso(Meta meta)
    {
        if (meta.SemAlvo)
        {
            return Icones.BrushDeRecurso("BrushAccentTexto");
        }

        double p = meta.Progresso;
        string chave = p >= 0.75 ? "BrushEntrada" : p >= 0.50 ? "BrushAviso" : "BrushSaida";
        return Icones.BrushDeRecurso(chave);
    }
}

public sealed class LinhaCompra
{
    public LinhaCompra(CompraCartaoCredito compra, DateOnly hoje)
    {
        Compra = compra;
        Nome = compra.Nome;
        string entrada = compra.ValorEntradaCentavos > 0
            ? $" · entrada {Formatacao.Moeda(compra.ValorEntradaCentavos)}"
            : "";
        Detalhe = $"{compra.Parcelas}x de {Formatacao.Moeda(compra.ValorParcelaCentavos)}{entrada}"
            + $" · pagas {compra.ParcelasPagas}/{compra.Parcelas}"
            + $" · total {Formatacao.Moeda(compra.ValorTotalCentavos)}"
            + $" · vence em {Formatacao.Data(compra.Vencimento)}";

        var status = compra.CalcularStatusVencimento(hoje);
        CorAviso = Icones.BrushDeRecurso(status switch
        {
            StatusVencimento.Vermelho => "BrushSaida",
            StatusVencimento.Laranja => "BrushAviso",
            _ => "BrushEntrada"
        });
        Aviso = compra.AvisoVencimento(hoje);
        AvisoVisivel = !string.IsNullOrEmpty(Aviso);
        ValorParcela = Formatacao.Moeda(compra.ValorParcelaCentavos);
        Icone = Icones.CarregarTintido("credito.png", Icones.CorIconeCategoria());
    }

    public IImage? Icone { get; }
    public CompraCartaoCredito Compra { get; }
    public string Nome { get; }
    public string Detalhe { get; }
    public string ValorParcela { get; }
    public string Aviso { get; }
    public bool AvisoVisivel { get; }
    public IBrush CorAviso { get; }
}

public sealed class LinhaEmprestimo
{
    public LinhaEmprestimo(Emprestimo emprestimo)
    {
        Emprestimo = emprestimo;
        Nome = emprestimo.Nome;
        // D-30: marca na lista os registros que são anotação (sem movimentação).
        DataTexto = "Pagamento em " + Formatacao.Data(emprestimo.DataPagamento)
            + (emprestimo.GerarMovimentacao ? string.Empty : " · somente anotação");
        Valor = Formatacao.Moeda(emprestimo.ValorCentavos);
        Icone = Icones.CarregarTintido("emprestimo.png", Icones.CorIconeCategoria());
    }

    public IImage? Icone { get; }
    public Emprestimo Emprestimo { get; }
    public string Nome { get; }
    public string DataTexto { get; }
    public string Valor { get; }
}

/// <summary>Linha da sessão "A pagar" (compromissos recorrentes com pessoas).</summary>
public sealed class LinhaPagamentoPessoal
{
    public LinhaPagamentoPessoal(PagamentoPessoal pagamento, DateOnly hoje)
    {
        Pagamento = pagamento;
        Nome = pagamento.Nome;
        var status = pagamento.CalcularStatusVencimento(hoje);
        CorAviso = Icones.BrushDeRecurso(status switch
        {
            StatusVencimento.Vermelho => "BrushSaida",
            StatusVencimento.Laranja => "BrushAviso",
            _ => "BrushEntrada"
        });
        Aviso = pagamento.AvisoVencimento(hoje);
        AvisoVisivel = !string.IsNullOrEmpty(Aviso);
        Detalhe = "Vence em " + Formatacao.Data(pagamento.ProximoVencimento)
            + (string.IsNullOrWhiteSpace(pagamento.Comentario) ? "" : " · " + pagamento.Comentario)
            + (pagamento.Ativo ? "" : " · pausado");
        Valor = Formatacao.Moeda(pagamento.ValorCentavos);
        Icone = Icones.CarregarTintido("categoria/saida.png", Icones.CorIconeCategoria());
    }

    public IImage? Icone { get; }
    public PagamentoPessoal Pagamento { get; }
    public string Nome { get; }
    public string Detalhe { get; }
    public string Valor { get; }
    public string Aviso { get; }
    public bool AvisoVisivel { get; }
    public IBrush CorAviso { get; }
}

/// <summary>Item do banner "Próximos pagamentos" do dashboard (cartão + A pagar).</summary>
public sealed class LinhaVencimento
{
    public LinhaVencimento(string titulo, string aviso, string valor, IBrush cor)
    {
        Titulo = titulo;
        Aviso = aviso;
        Valor = valor;
        Cor = cor;
    }

    public string Titulo { get; }
    public string Aviso { get; }
    public string Valor { get; }
    public IBrush Cor { get; }
}
