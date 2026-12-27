using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class MetasView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos;

    public MetasView(Servicos servicos)
    {
        InitializeComponent();
        _servicos = servicos;
        Atualizar();
    }

    public void Atualizar()
    {
        var metas = _servicos.Metas.ListarTodasMetas()
            .Select(m => new LinhaMeta(m))
            .ToList();
        ListaMetas.ItemsSource = metas;
        EstadoVazio.IsVisible = metas.Count == 0;
    }

    private async void NovaMeta(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e) => await AbrirDialogo(null);

    private async void EditarMeta(object? sender, TappedEventArgs e)
    {
        if (InteracaoAvalonia.ItemSelecionado(ListaMetas, out LinhaMeta? linha) && linha is not null)
        {
            await AbrirDialogo(linha.Meta);
        }
    }

    private async Task AbrirDialogo(Meta? meta)
    {
        var dialogo = new Dialogos.MetaDialog(_servicos);
        dialogo.Configurar(meta);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }
}
