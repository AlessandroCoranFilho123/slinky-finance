using System.IO.Pipes;
using System.Security.Cryptography;
using System.Text;
using SlinkyFinance.Data;

namespace SlinkyFinance.Avalonia;

/// <summary>
/// Instância única multiplataforma (equivalente robusto ao mutex nomeado + FindWindow do
/// WPF, sem <c>Microsoft.Windows.AppLifecycle</c>). Combina:
/// <list type="bullet">
/// <item><description>um arquivo de lock (<c>instancia.lock</c>, <see cref="FileShare.None"/>)
/// na pasta de dados — o SO o libera quando o processo morre, evitando locks zumbis;</description></item>
/// <item><description>um named pipe (AF_UNIX no Linux, <c>\\.\pipe</c> no Windows) para IPC: a
/// instância secundária conecta e a primária é avisada (<see cref="Ativada"/>) para trazer a
/// janela para frente.</description></item>
/// </list>
/// O nome do pipe deriva da pasta de dados (única por usuário/instalação), evitando colisão
/// entre usuários no Linux. Toda a camada de IPC é best-effort: se o pipe falhar, a instância
/// secundária ainda assim sai (o lock já garante instância única), apenas sem ativação.
/// </summary>
public sealed class InstanciaUnica : IDisposable
{
    private readonly string _pipeName;
    private FileStream? _lock;
    private NamedPipeServerStream? _server;
    private CancellationTokenSource? _cts;
    private Task? _loop;

    /// <summary>Disparada na instância primária quando outra instancia pede ativação.</summary>
    public event Action? Ativada;

    private InstanciaUnica()
    {
        _pipeName = "SlinkyFinance-" + Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(Database.PastaDados)))[..16];
    }

    /// <summary>
    /// Torna este processo a instância primária. Devolve a instância (com o servidor de IPC
    /// ativo) para quem conseguiu o lock; devolve <see langword="null"/> quando já existe uma
    /// instância em execução — nesse caso ela foi sinalizada para se ativars e este processo
    /// deve encerrar.
    /// </summary>
    public static InstanciaUnica? TentarCriar()
    {
        var instancia = new InstanciaUnica();

        try
        {
            Directory.CreateDirectory(Database.PastaDados);
            instancia._lock = new FileStream(
                Path.Combine(Database.PastaDados, "instancia.lock"),
                FileMode.OpenOrCreate,
                FileAccess.ReadWrite,
                FileShare.None);
        }
        catch (IOException)
        {
            // lock ocupado: há uma instância viva; pede ativação e devolve null
            instancia.SinalizarInstanciaExistente();
            instancia.Dispose();
            return null;
        }

        instancia.IniciarServidor();
        return instancia;
    }

    private void SinalizarInstanciaExistente()
    {
        try
        {
            using var cliente = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out);
            cliente.Connect(2000);
            // a simples conexão já completa o WaitForConnectionAsync do servidor
        }
        catch
        {
            // pipe indisponível (primária zumbi/sem IPC): o lock continua valendo e
            // este processo encerra mesmo assim, evitando duas instâncias no banco
        }
    }

    private void IniciarServidor()
    {
        _cts = new CancellationTokenSource();
        _server = new NamedPipeServerStream(
            _pipeName,
            PipeDirection.InOut,
            1,
            PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous);

        _loop = Task.Run(async () =>
        {
            while (!_cts.IsCancellationRequested)
            {
                try
                {
                    await _server.WaitForConnectionAsync(_cts.Token);
                    Ativada?.Invoke();
                    _server.Disconnect();
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch
                {
                    // falha de IPC não derruba o aplicativo
                    break;
                }
            }
        });
    }

    public void Dispose()
    {
        try { _cts?.Cancel(); } catch { }

        try
        {
            if (_server is { IsConnected: true })
            {
                _server.Disconnect();
            }
        }
        catch { }

        _server?.Dispose();
        _lock?.Dispose();
        _cts?.Dispose();
    }
}
