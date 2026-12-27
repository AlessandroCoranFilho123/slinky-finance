using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace SlinkyFinance.Avalonia.Dialogos;

/// <summary>Conjunto de botões do diálogo de mensagem (equivalente ao MessageBoxButton do WPF).</summary>
public enum DialogoBotoes
{
    Ok,
    OkCancelar,
    SimNao
}

/// <summary>Resultado do diálogo de mensagem (equivalente ao MessageBoxResult do WPF).</summary>
public enum DialogoResultado
{
    Ok,
    Cancelar,
    Sim,
    Nao
}

/// <summary>
/// Substitui o <c>MessageBox</c> do WPF (que não existe no Avalonia 12): diálogo modal
/// reutilizável para confirmações (Sim/Não), OK/Cancelar e mensagens simples (OK).
/// Mantém o visual do aplicativo (fundo, texto e botões tematizados) e o comportamento
/// pt-BR. O resultado é devolvido via <see cref="MostrarAsync"/>.
/// </summary>
public partial class DialogoMensagem : Window
{
    private readonly TaskCompletionSource<DialogoResultado> _tcs =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    // fechamento pela borda (sem botão) conta como cancelamento
    private DialogoResultado _resultado = DialogoResultado.Cancelar;

    internal DialogoMensagem(string titulo, string mensagem, DialogoBotoes botoes)
    {
        InitializeComponent();
        Title = titulo;
        TxtMensagem.Text = mensagem;

        switch (botoes)
        {
            case DialogoBotoes.Ok:
                BotaoOk.IsVisible = true;
                BotaoOk.IsDefault = true;
                break;
            case DialogoBotoes.OkCancelar:
                BotaoCancelar.IsVisible = true;
                BotaoCancelar.IsCancel = true;
                BotaoOk.IsVisible = true;
                BotaoOk.IsDefault = true;
                break;
            case DialogoBotoes.SimNao:
                BotaoSim.IsVisible = true;
                BotaoSim.IsDefault = true;
                BotaoNao.IsVisible = true;
                BotaoNao.IsCancel = true;
                break;
        }
    }

    internal Task<DialogoResultado> ResultadoInterno => _tcs.Task;

    /// <summary>
    /// Mostra o diálogo e devolve o resultado. Com <paramref name="owner"/>, é modal
    /// (centrado e à frente da janela dona); sem owner, é uma janela solta (ex.: erro de
    /// inicialização antes da janela principal existir).
    /// </summary>
    public static async Task<DialogoResultado> MostrarAsync(
        Window? owner,
        string mensagem,
        string titulo,
        DialogoBotoes botoes = DialogoBotoes.Ok)
    {
        var dialogo = new DialogoMensagem(titulo, mensagem, botoes);

        if (owner is not null)
        {
            await dialogo.ShowDialog<DialogoResultado>(owner);
        }
        else
        {
            dialogo.Show();
            await dialogo.ResultadoInterno;
        }

        return dialogo._resultado;
    }

    private void Fechar(DialogoResultado resultado)
    {
        _resultado = resultado;
        _tcs.TrySetResult(resultado);
        Close(resultado);
    }

    protected override void OnClosed(System.EventArgs e)
    {
        // Fechar pela borda (sem botão) conta como cancelamento e libera o await de MostrarAsync.
        _tcs.TrySetResult(_resultado);
        base.OnClosed(e);
    }

    private void AoOk(object? sender, RoutedEventArgs e) => Fechar(DialogoResultado.Ok);

    private void AoCancelar(object? sender, RoutedEventArgs e) => Fechar(DialogoResultado.Cancelar);

    private void AoSim(object? sender, RoutedEventArgs e) => Fechar(DialogoResultado.Sim);

    private void AoNao(object? sender, RoutedEventArgs e) => Fechar(DialogoResultado.Nao);
}
