using Avalonia.Controls;
using Avalonia.Interactivity;

namespace SlinkyFinance.Avalonia;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }

    private void Navegar(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tela })
        {
            TituloConteudo.Text = tela;
            DescricaoConteudo.Text = tela == "Início"
                ? "A interface Avalonia está pronta para receber a primeira tela migrada."
                : $"A tela {tela} será migrada na próxima fatia, usando os serviços compartilhados do Core.";
        }
    }

    private void AlternarTema(object? sender, RoutedEventArgs e)
    {
        if (global::Avalonia.Application.Current is App app)
        {
            app.AlternarTema();
        }
    }
}
