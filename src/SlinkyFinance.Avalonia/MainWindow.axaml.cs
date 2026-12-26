using Avalonia.Controls;
using Avalonia.Interactivity;
using SlinkyFinance;

namespace SlinkyFinance.Avalonia;

public partial class MainWindow : Window
{
    private readonly Servicos? _servicos;

    public MainWindow()
    {
        InitializeComponent();
    }

    public MainWindow(Servicos servicos) : this()
    {
        _servicos = servicos;
        MostrarTela("Início");
    }

    private void Navegar(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string tela })
        {
            MostrarTela(tela);
        }
    }

    private void MostrarTela(string tela)
    {
        AreaConteudo.Content = tela == "Início" && _servicos is not null
            ? new DashboardView(_servicos)
            : new Border
            {
                Padding = new global::Avalonia.Thickness(22),
                Background = this.FindResource("BrushCard") as global::Avalonia.Media.IBrush,
                BorderBrush = this.FindResource("BrushCardBorder") as global::Avalonia.Media.IBrush,
                BorderThickness = new global::Avalonia.Thickness(1),
                CornerRadius = new global::Avalonia.CornerRadius(8),
                Child = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        new TextBlock { Text = tela, FontSize = 30, FontWeight = global::Avalonia.Media.FontWeight.Bold },
                        new TextBlock
                        {
                            Text = $"A tela {tela} será migrada na próxima fatia, usando os serviços compartilhados do Core.",
                            TextWrapping = global::Avalonia.Media.TextWrapping.Wrap,
                            Foreground = this.FindResource("BrushTextSecondary") as global::Avalonia.Media.IBrush
                        }
                    }
                }
            };
    }

    private void AlternarTema(object? sender, RoutedEventArgs e)
    {
        if (global::Avalonia.Application.Current is App app)
        {
            app.AlternarTema();
        }
    }
}
