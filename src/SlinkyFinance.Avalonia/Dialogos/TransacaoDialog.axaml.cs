using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Data;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia.Dialogos;

public partial class TransacaoDialog : Window
{
    private static readonly Categoria[] CategoriasEntrada =
    {
        Categoria.Salario, Categoria.Emprestimo, Categoria.RetirarMeta, Categoria.Outros
    };

    private static readonly Categoria[] CategoriasSaida =
    {
        Categoria.Emprestimo, Categoria.Alimentacao, Categoria.Aluguel, Categoria.Transporte,
        Categoria.Internet, Categoria.Agua, Categoria.Luz, Categoria.Compras,
        Categoria.Educacao, Categoria.AdicionarMeta, Categoria.Outros
    };

    private readonly Servicos? _servicos;
    private Transacao? _emEdicao;
    private bool _carregando;

    public TransacaoDialog()
    {
        InitializeComponent();
    }

    public TransacaoDialog(Servicos servicos) : this()
    {
        _servicos = servicos;
        Icone.Source = Icones.CarregarDeDialogo("transacao.png");
    }

    /// <summary>transacao nula → modo criação; não nula → modo edição/exclusão.</summary>
    public void Configurar(Transacao? transacao)
    {
        if (_servicos is null)
        {
            return;
        }

        _carregando = true;
        _emEdicao = transacao;

        ComboCarteira.ItemsSource = _servicos.Carteiras.ListarCarteiras();

        if (transacao is null)
        {
            CampoData.DataSelecionada = DateTime.Today;
            BotaoSalvar.Content = "Salvar";
            BotaoExcluir.IsVisible = false;
            BotaoEntrada.IsChecked = true;
            ComboCarteira.SelectedItem = ((List<Carteira>)ComboCarteira.ItemsSource).FirstOrDefault();
        }
        else
        {
            TxtTitulo.Text = "Detalhes da transação";
            Title = "Detalhes da transação";
            CampoData.DataSelecionada = transacao.Data.ToDateTime(TimeOnly.MinValue);
            CampoValor.Text = (transacao.ValorCentavos / 100m).ToString("N2", Formatacao.CulturaBr);
            CampoComentario.Text = transacao.Comentario;
            ComboCarteira.SelectedItem = ((List<Carteira>)ComboCarteira.ItemsSource)
                .FirstOrDefault(c => c.Id == (transacao.CarteiraId ?? Database.CarteiraBancoId));
            BotaoSalvar.Content = "Atualizar";
            BotaoExcluir.IsVisible = true;
            BotaoEntrada.IsChecked = transacao.Tipo == TipoTransacao.Entrada;
            BotaoSaida.IsChecked = transacao.Tipo == TipoTransacao.Saida;
        }

        AtualizarEstadoTipo(transacao);

        // SF-023: pré-seleciona a meta da transação em edição.
        if (transacao?.MetaId is not null && ComboMeta.ItemsSource is List<Meta> metas)
        {
            ComboMeta.SelectedItem = metas.FirstOrDefault(m => m.Id == transacao.MetaId);
            AtualizarInfoMeta();
        }

        _carregando = false;
        CampoValor.Focus();
        // cursor no fim do texto do valor
        CampoValor.CaretIndex = CampoValor.Text?.Length ?? 0;
    }

    private TipoTransacao TipoAtual => BotaoEntrada.IsChecked == true ? TipoTransacao.Entrada : TipoTransacao.Saida;

    private Categoria? CategoriaAtual => (ComboCategoria.SelectedItem as ItemCombo)?.Valor;

    private void AoMudarTipo(object? sender, RoutedEventArgs e)
    {
        if (_carregando)
        {
            return;
        }

        // ToggleButtons independentes: garante sempre exatamente um tipo marcado (SF-003).
        if (BotaoEntrada.IsChecked != true && BotaoSaida.IsChecked != true)
        {
            (sender as ToggleButton ?? BotaoEntrada).IsChecked = true;
            return;
        }

        if (BotaoEntrada.IsChecked == true && BotaoSaida.IsChecked == true)
        {
            if (sender == BotaoEntrada)
            {
                BotaoSaida.IsChecked = false;
            }
            else
            {
                BotaoEntrada.IsChecked = false;
            }

            return;
        }

        AtualizarEstadoTipo(null);
    }

    private void AtualizarEstadoTipo(Transacao? transacao)
    {
        var categorias = TipoAtual == TipoTransacao.Entrada ? CategoriasEntrada : CategoriasSaida;
        ComboCategoria.ItemsSource = categorias
            .Select(c => new ItemCombo(c.NomeExibicao(), c))
            .ToList();

        Categoria? selecionada = transacao?.Categoria;
        if (selecionada is not null && categorias.Contains(selecionada.Value))
        {
            ComboCategoria.SelectedItem = ((List<ItemCombo>)ComboCategoria.ItemsSource)
                .First(i => i.Valor == selecionada.Value);
        }
        else
        {
            ComboCategoria.SelectedItem = null;
            AtualizarVisibilidadeMeta(null);
        }
    }

    private void AoMudarCategoria(object? sender, SelectionChangedEventArgs e)
    {
        AtualizarVisibilidadeMeta(CategoriaAtual);
        AtualizarInfoMeta();
    }

    private void AtualizarVisibilidadeMeta(Categoria? categoria)
    {
        bool precisaMeta = categoria is Categoria.AdicionarMeta or Categoria.RetirarMeta;
        BoxMeta.IsVisible = precisaMeta;

        if (precisaMeta && _servicos is not null)
        {
            ComboMeta.ItemsSource = _servicos.Metas.ListarTodasMetas();
            ComboMeta.SelectedItem = null;
        }
    }

    private void AoMudarMeta(object? sender, SelectionChangedEventArgs e) => AtualizarInfoMeta();

    private void AtualizarInfoMeta()
    {
        if (ComboMeta.SelectedItem is not Meta meta)
        {
            TxtInfoMeta.Text = "";
            return;
        }

        TxtInfoMeta.Text = CategoriaAtual switch
        {
            Categoria.AdicionarMeta => $"Faltam {Formatacao.Moeda(meta.RestanteParaAlvo)} para atingir a meta",
            Categoria.RetirarMeta => $"Disponível: {Formatacao.Moeda(meta.AtualCentavos)}",
            _ => ""
        };
    }

    private void ValidarDigitoValor(object? sender, TextInputEventArgs e) => MascaraValor.ValidarDigito(sender, e);

    private void FormatarValorAoSair(object? sender, FocusChangedEventArgs e) => MascaraValor.FormatarAoSair(sender, e);

    private void Salvar(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null)
        {
            return;
        }

        MostrarErro(null);

        try
        {
            long valorCentavos = ValorMonetario.ParseCentavos(CampoValor.Text ?? "");
            if (valorCentavos <= 0)
            {
                MostrarErro("Valor deve ser maior que zero");
                return;
            }

            if (CampoData.DataSelecionada is null)
            {
                MostrarErro("Selecione uma data");
                return;
            }

            var categoria = CategoriaAtual;
            if (categoria is null)
            {
                MostrarErro("Selecione uma categoria");
                return;
            }

            var carteira = ComboCarteira.SelectedItem as Carteira;
            if (carteira is null)
            {
                MostrarErro("Selecione uma carteira");
                return;
            }

            bool exigeMeta = categoria is Categoria.AdicionarMeta or Categoria.RetirarMeta;
            var meta = exigeMeta ? ComboMeta.SelectedItem as Meta : null;
            if (exigeMeta && meta is null)
            {
                MostrarErro("Selecione uma meta");
                return;
            }

            DateOnly data = DateOnly.FromDateTime(CampoData.DataSelecionada.Value);

            if (_emEdicao is null)
            {
                _servicos.Transacoes.Registrar(TipoAtual, categoria.Value, valorCentavos, meta,
                    CampoComentario.Text ?? "", data, carteira.Id);
            }
            else
            {
                _servicos.Transacoes.Atualizar(_emEdicao.Id, TipoAtual, categoria.Value, valorCentavos, meta,
                    CampoComentario.Text ?? "", data, carteira.Id);
            }

            Close(true);
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
        }
        catch (Exception ex)
        {
            App.RegistrarLog(ex.ToString());
            MostrarErro("Erro ao salvar transação: " + ex.Message);
        }
    }

    private async void Excluir(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null || _emEdicao is null)
        {
            return;
        }

        var resposta = await DialogoMensagem.MostrarAsync(this,
            "Tem certeza que deseja excluir esta transação?",
            "Excluir transação", DialogoBotoes.SimNao);

        if (resposta != DialogoResultado.Sim)
        {
            return;
        }

        try
        {
            _servicos.Transacoes.ExcluirTransacao(_emEdicao.Id);
            Close(true);
        }
        catch (Exception ex)
        {
            App.RegistrarLog(ex.ToString());
            MostrarErro("Erro ao excluir: " + ex.Message);
        }
    }

    private void Cancelar(object? sender, RoutedEventArgs e) => Close(false);

    private void MostrarErro(string? mensagem)
    {
        if (mensagem is null)
        {
            TxtErro.IsVisible = false;
            TxtErro.Text = "";
        }
        else
        {
            TxtErro.Text = mensagem;
            TxtErro.IsVisible = true;
        }
    }

    private sealed record ItemCombo(string Rotulo, Categoria Valor)
    {
        public override string ToString() => Rotulo;
    }
}
