using System.Text;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class TransacoesView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos;
    private List<Transacao> _resultado = new();

    public TransacoesView(Servicos servicos)
    {
        InitializeComponent();
        _servicos = servicos;

        // "Todos" + categorias; a coleção é populada em código (ItensSource), como no WPF.
        ComboTipo.ItemsSource = new[] { "Todos", "Entrada", "Saída" };
        ComboTipo.SelectedIndex = 0;

        var itens = new List<ItemCombo> { new("Todas", null) };
        itens.AddRange(Enum.GetValues<Categoria>()
            .Select(c => new ItemCombo(c.NomeExibicao(), c)));
        ComboCategoria.ItemsSource = itens;
        ComboCategoria.SelectedIndex = 0;

        Atualizar();
    }

    public void Atualizar() => AplicarFiltros();

    private sealed record ItemCombo(string Rotulo, Categoria? Valor)
    {
        public override string ToString() => Rotulo;
    }

    private void AoMudarFiltro(object? sender, SelectionChangedEventArgs e) => AplicarFiltros();

    private void AoMudarBusca(object? sender, TextChangedEventArgs e) => AplicarFiltros();

    private void AoMudarData(object? sender, EventArgs e) => AplicarFiltros();

    private TipoTransacao? TipoSelecionado => (ComboTipo.SelectedItem as string) switch
    {
        "Entrada" => TipoTransacao.Entrada,
        "Saída" => TipoTransacao.Saida,
        _ => null
    };

    private Categoria? CategoriaSelecionada => (ComboCategoria.SelectedItem as ItemCombo)?.Valor;

    private void AplicarFiltros()
    {
        if (ListaTransacoes is null || ComboTipo is null || ComboCategoria is null)
        {
            return;
        }

        var filtro = new TransacaoFiltro(
            CampoBusca.Text ?? "",
            TipoSelecionado,
            CategoriaSelecionada,
            DataInicio.DataSelecionada is null ? null : DateOnly.FromDateTime(DataInicio.DataSelecionada.Value),
            DataFim.DataSelecionada is null ? null : DateOnly.FromDateTime(DataFim.DataSelecionada.Value));

        _resultado = _servicos.Transacoes.ListarPorFiltro(filtro);

        var nomesCarteiras = _servicos.Carteiras.ListarCarteiras()
            .ToDictionary(c => c.Id, c => c.Nome);

        ListaTransacoes.ItemsSource = _resultado
            .Select(t => new LinhaTransacao(t, nomesCarteiras.GetValueOrDefault(t.CarteiraId ?? Database.CarteiraBancoId, "")))
            .ToList();
        EstadoVazio.IsVisible = _resultado.Count == 0;
        TxtEstadoVazio.Text = TemFiltrosAtivos()
            ? "Nenhuma transação corresponde aos filtros"
            : "Nenhuma transação encontrada";

        long entradas = _resultado.Where(t => t.Tipo == TipoTransacao.Entrada).Sum(t => t.ValorCentavos);
        long saidas = _resultado.Where(t => t.Tipo == TipoTransacao.Saida).Sum(t => t.ValorCentavos);
        TxtEntradas.Text = Formatacao.Moeda(entradas);
        TxtSaidas.Text = Formatacao.Moeda(saidas);
        TxtSaldoFiltro.Text = Formatacao.Moeda(entradas - saidas);
        TxtTotal.Text = $"Total: {_resultado.Count} transação(ões)";
    }

    private bool TemFiltrosAtivos() =>
        !string.IsNullOrWhiteSpace(CampoBusca.Text)
        || TipoSelecionado is not null
        || CategoriaSelecionada is not null
        || DataInicio.DataSelecionada is not null
        || DataFim.DataSelecionada is not null;

    private void LimparFiltros(object? sender, RoutedEventArgs e)
    {
        CampoBusca.Text = "";
        ComboTipo.SelectedIndex = 0;
        ComboCategoria.SelectedIndex = 0;
        DataInicio.DataSelecionada = null;
        DataFim.DataSelecionada = null;
        AplicarFiltros();
    }

    private async void NovaTransacao(object? sender, RoutedEventArgs e) => await AbrirDialogo(null);

    private async void EditarTransacao(object? sender, TappedEventArgs e)
    {
        if (InteracaoAvalonia.ItemSelecionado(ListaTransacoes, out LinhaTransacao? linha) && linha is not null)
        {
            await AbrirDialogo(linha.Transacao);
        }
    }

    private async Task AbrirDialogo(Transacao? transacao)
    {
        var dialogo = new Dialogos.TransacaoDialog(_servicos);
        dialogo.Configurar(transacao);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            AplicarFiltros();
        }
    }

    private async void ExportarCsv(object? sender, RoutedEventArgs e)
        => await ExportarAsync(
            "Exportar transações (.csv)", "csv",
            "\uFEFF" + TransacaoCsvExporter.Formatar(_resultado),
            new UTF8Encoding(false));

    private async void ExportarTxt(object? sender, RoutedEventArgs e)
        => await ExportarAsync(
            "Exportar transações (.txt)", "txt",
            TransacaoTxtExporter.Formatar(_resultado),
            Encoding.UTF8);

    /// <summary>Salva via <see cref="IStorageProvider"/> (equivalente multiplataforma ao
    /// SaveFileDialog do WPF). O conteúdo vem de <c>Formatar</c> (fonte única do Core); o
    /// BOM do CSV é gravado à mão, como no exportador de caminho.</summary>
    private async Task ExportarAsync(string titulo, string extensao, string conteudo, Encoding encoding)
    {
        var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
        if (provider is null)
        {
            return;
        }

        var opcoes = new FilePickerSaveOptions
        {
            Title = titulo,
            SuggestedFileName = $"transacoes-{DateTime.Today:yyyy-MM-dd}.{extensao}",
            DefaultExtension = extensao
        };

        var arquivo = await provider.SaveFilePickerAsync(opcoes);
        if (arquivo is null)
        {
            return;
        }

        var owner = TopLevel.GetTopLevel(this) as Window;
        try
        {
            await using var fluxo = await arquivo.OpenWriteAsync();
            await using var writer = new StreamWriter(fluxo, encoding);
            await writer.WriteAsync(conteudo);
            await writer.FlushAsync();

            if (owner is not null)
            {
                await Dialogos.DialogoMensagem.MostrarAsync(owner, "Transações exportadas com sucesso.", "Exportação");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            if (owner is not null)
            {
                await Dialogos.DialogoMensagem.MostrarAsync(
                    owner, $"Não foi possível salvar o arquivo:\n{ex.Message}", "Exportação");
            }
        }
    }
}
