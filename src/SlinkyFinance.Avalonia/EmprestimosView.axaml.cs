using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml;
using SlinkyFinance.Models;
using SlinkyFinance.Services;

namespace SlinkyFinance.Avalonia;

public partial class EmprestimosView : UserControl, IViewAtualizavel
{
    private readonly Servicos _servicos;

    public EmprestimosView(Servicos servicos)
    {
        InitializeComponent();
        _servicos = servicos;
        Atualizar();
    }

    public void Atualizar()
    {
        TxtEmprestei.Text = Formatacao.Moeda(_servicos.Emprestimos.TotalPorTipoCentavos(TipoEmprestimo.Emprestei));
        TxtPedi.Text = Formatacao.Moeda(_servicos.Emprestimos.TotalPorTipoCentavos(TipoEmprestimo.PediEmprestado));

        var emprestei = _servicos.Emprestimos.ListarPorTipo(TipoEmprestimo.Emprestei)
            .Select(e => new LinhaEmprestimo(e))
            .ToList();
        var pedi = _servicos.Emprestimos.ListarPorTipo(TipoEmprestimo.PediEmprestado)
            .Select(e => new LinhaEmprestimo(e))
            .ToList();
        ListaEmprestei.ItemsSource = emprestei;
        ListaPedi.ItemsSource = pedi;
        EstadoEmprestei.IsVisible = emprestei.Count == 0;
        EstadoPedi.IsVisible = pedi.Count == 0;
    }

    private async void NovoEmprestimo(object? sender, global::Avalonia.Interactivity.RoutedEventArgs e) => await AbrirDialogo(null);

    private async void EditarSelecionado(object? sender, TappedEventArgs e)
    {
        if (sender is ListBox lista &&
            InteracaoAvalonia.ItemSelecionado(lista, out LinhaEmprestimo? linha) && linha is not null)
        {
            await AbrirDialogo(linha.Emprestimo);
        }
    }

    private async Task AbrirDialogo(Emprestimo? emprestimo)
    {
        var dialogo = new Dialogos.EmprestimoDialog(_servicos);
        dialogo.Configurar(emprestimo);
        if (await this.AbrirDialogoAsync(dialogo) == true)
        {
            Atualizar();
        }
    }
}
