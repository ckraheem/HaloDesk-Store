using System.IO.Pipes;
using System.Security.Principal;
using System.Text;

namespace HaloDesk.Platform.Windows.SingleInstance;

/// <summary>
/// Ensures one HaloDesk process per user session with a named <see cref="Mutex"/>. Later launches send a one-line
/// command to the first instance over a named pipe restricted to the current user.
/// </summary>
public sealed class SingleInstanceGuard : IDisposable
{
    private readonly string _mutexName;
    private readonly string _pipeName;
    private readonly CancellationTokenSource _cts = new();
    private Mutex? _mutex;
    private bool _owned;

    /// <summary>Initializes a new instance of the <see cref="SingleInstanceGuard"/> class.</summary>
    /// <param name="appId">Application id used in the mutex and pipe names.</param>
    public SingleInstanceGuard(string appId)
    {
        using var identity = WindowsIdentity.GetCurrent();
        var user = identity.User?.Value ?? Environment.UserName;
        var session = System.Diagnostics.Process.GetCurrentProcess().SessionId;
        _mutexName = $@"Local\{appId}.{user}";
        _pipeName = $"{appId}.{user}.{session}";
    }

    /// <summary>Tries to become the primary instance.</summary>
    /// <returns><see langword="true"/> if this is the first instance.</returns>
    public bool TryAcquire()
    {
        _mutex = new Mutex(initiallyOwned: true, _mutexName, out var createdNew);
        if (!createdNew)
        {
            try
            {
                // A previous instance that crashed leaves an abandoned mutex we can take over.
                _owned = _mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                _owned = true;
            }

            return _owned;
        }

        _owned = true;
        return true;
    }

    /// <summary>Sends a command to the primary instance.</summary>
    /// <param name="command">Single-line command, e.g. <c>open-settings</c>.</param>
    /// <param name="timeout">How long to wait for the primary instance.</param>
    /// <returns><see langword="true"/> if the command was delivered.</returns>
    public async Task<bool> SignalPrimaryAsync(string command, TimeSpan timeout)
    {
        try
        {
            using var client = new NamedPipeClientStream(".", _pipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
            using var cts = new CancellationTokenSource(timeout);
            await client.ConnectAsync(cts.Token).ConfigureAwait(false);
            var bytes = Encoding.UTF8.GetBytes(command + "\n");
            await client.WriteAsync(bytes, cts.Token).ConfigureAwait(false);
            await client.FlushAsync(cts.Token).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or TimeoutException or UnauthorizedAccessException)
        {
            return false;
        }
    }

    /// <summary>Starts listening for commands from later instances. <paramref name="onCommand"/> runs on a thread-pool thread.</summary>
    /// <param name="onCommand">Callback for each received command.</param>
    /// <param name="onError">Callback for listener errors; listening continues.</param>
    public void StartListening(Action<string> onCommand, Action<Exception> onError)
    {
        ArgumentNullException.ThrowIfNull(onCommand);
        ArgumentNullException.ThrowIfNull(onError);
        _ = Task.Run(() => ListenAsync(onCommand, onError, _cts.Token));
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _cts.Cancel();
        _cts.Dispose();
        if (_mutex is not null)
        {
            if (_owned)
            {
                _mutex.ReleaseMutex();
            }

            _mutex.Dispose();
        }
    }

    private async Task ListenAsync(Action<string> onCommand, Action<Exception> onError, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var server = new NamedPipeServerStream(
                    _pipeName,
                    PipeDirection.In,
                    1,
                    PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await server.WaitForConnectionAsync(ct).ConfigureAwait(false);
                using var reader = new StreamReader(server, Encoding.UTF8);
                var line = await reader.ReadLineAsync(ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(line) && line.Length <= 256)
                {
                    onCommand(line.Trim());
                }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                return;
            }
#pragma warning disable CA1031 // The listener must survive any single bad connection.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                onError(ex);
                await Task.Delay(250, CancellationToken.None).ConfigureAwait(false);
            }
        }
    }
}
