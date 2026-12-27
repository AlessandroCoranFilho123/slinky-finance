using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia.Dialogos;

public partial class MetaDialog : Window
{
    private readonly Servicos? _servicos;
    private Meta? _emEdicao;

    public MetaDialog()
    {
        InitializeComponent();
    }

    public MetaDialog(Servicos servicos) : this()
    {
        _servicos = servicos;
        Icone.Source = Icones.CarregarDeDialogo("meta.png");
    }

    public void Configurar(Meta? meta)
    {
        _emEdicao = meta;

        if (meta is null)
        {
            CampoValor.Text = "";
            BotaoSalvar.Content = "Salvar";
            return;
        }

        TxtTitulo.Text = "Detalhes da meta";
        Title = "Detalhes da meta";
        CampoNome.Text = meta.Nome;
        CampoValor.Text = meta.AlvoCentavos is null
            ? ""
            : (meta.AlvoCentavos.Value / 100m).ToString("N2", Formatacao.CulturaBr);
        BotaoSalvar.Content = "Atualizar";
        BotaoExcluir.IsVisible = true;
        BoxProgresso.IsVisible = true;
        AtualizarProgresso();
    }

    private void AtualizarProgresso()
    {
        if (_emEdicao is null)
        {
            return;
        }

        // Valor mostrado em tela é a fonte da verdade durante a edição.
        long alvo;
        try
        {
            alvo = ValorMonetario.ParseCentavos(CampoValor.Text ?? "");
        }
        catch (ArgumentException)
        {
            alvo = _emEdicao.AlvoCentavos ?? 0;
        }

        TxtAtual.Text = Formatacao.Moeda(_emEdicao.AtualCentavos);
        TxtRestante.Text = alvo > _emEdicao.AtualCentavos
            ? Formatacao.Moeda(alvo - _emEdicao.AtualCentavos)
            : "-";
        TxtProgresso.Text = alvo > 0
            ? $"{Math.Min(100, Math.Round(_emEdicao.AtualCentavos * 100.0 / alvo))}%"
            : "0%";
    }

    private void ValidarDigitoValor(object? sender, TextInputEventArgs e) => MascaraValor.ValidarDigito(sender, e);

    private void FormatarAoSair(object? sender, FocusChangedEventArgs e) => MascaraValor.FormatarAoSair(sender, e);

    private void Salvar(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null)
        {
            return;
        }

        MostrarErro(null);
        try
        {
            string nome = (CampoNome.Text ?? "").Trim();
            if (nome.Length == 0)
            {
                MostrarErro("Nome não pode estar vazio");
                return;
            }

            long alvo = ValorMonetario.ParseCentavos(CampoValor.Text ?? "");
            if (_emEdicao is null)
            {
                _servicos.Metas.CriarMeta(nome, alvo);
            }
            else
            {
                var meta = new Meta(_emEdicao.Id, nome, alvo, _emEdicao.AtualCentavos);
                _servicos.Metas.AtualizarMeta(meta);
            }

            Close(true);
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
        }
    }

    private async void Excluir(object? sender, RoutedEventArgs e)
    {
        if (_servicos is null || _emEdicao is null)
        {
            return;
        }

        var resposta = await DialogoMensagem.MostrarAsync(this,
            "Tem certeza que deseja excluir esta meta?\nAs transações vinculadas serão mantidas, mas perdem o vínculo.",
            "Excluir meta", DialogoBotoes.SimNao);

        if (resposta != DialogoResultado.Sim)
        {
            return;
        }

        try
        {
            _servicos.Metas.DeletarMeta(_emEdicao.Id);
            Close(true);
        }
        catch (ArgumentException ex)
        {
            MostrarErro(ex.Message);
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
}
