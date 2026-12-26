using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Styling;
using SlinkyFinance.Data;

namespace SlinkyFinance.Avalonia;

public partial class App : Application
{
    private Database? _database;

    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Database.MigrarDadosDaMarcaAntiga();
            _database = new Database(Database.CaminhoPadrao());
            _database.Initialize();
            desktop.MainWindow = new MainWindow(SlinkyFinance.ServicosFactory.Criar(_database));
            desktop.Exit += (_, _) => _database.Dispose();
        }

        base.OnFrameworkInitializationCompleted();
    }

    public void AlternarTema()
    {
        RequestedThemeVariant = RequestedThemeVariant == ThemeVariant.Dark
            ? ThemeVariant.Light
            : ThemeVariant.Dark;
    }
}
