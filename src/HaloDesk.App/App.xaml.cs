using System.Windows;
using HaloDesk.App.Hosting;
using HaloDesk.App.Shell;
using HaloDesk.Platform.Windows.SingleInstance;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace HaloDesk.App;

/// <summary>Application entry point: single-instance check, logging, Generic Host and the tray shell.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA1001", Justification = "Application is not IDisposable; owned resources are disposed in OnExit.")]
public partial class App : Application
{
    private const string AppId = "HaloDesk";
    private const string OpenSettingsCommand = "open-settings";

    private readonly long _startTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
    private SingleInstanceGuard? _guard;
    private IHost? _host;

    /// <inheritdoc />
    protected override async void OnStartup(StartupEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnStartup(e);

        _guard = new SingleInstanceGuard(AppId + StorePackage.TestSuffix);
        if (!_guard.TryAcquire())
        {
            // Another instance owns the session: ask it to open settings, then leave quietly.
            await _guard.SignalPrimaryAsync(OpenSettingsCommand, TimeSpan.FromSeconds(2)).ConfigureAwait(true);
            _guard.Dispose();
            _guard = null;
            Shutdown(0);
            return;
        }

        Log.Logger = AppLogging.CreateLogger();
        GlobalExceptionHandlers.Install(this);
        Log.Information("HaloDesk {Version} starting", typeof(App).Assembly.GetName().Version);

        try
        {
            _host = AppHost.Build(e.Args);
            Log.Debug("Host built after {ElapsedMs} ms", (long)System.Diagnostics.Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds);
            await _host.StartAsync().ConfigureAwait(true);
            Log.Debug("Host started after {ElapsedMs} ms", (long)System.Diagnostics.Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds);

            var shell = _host.Services.GetRequiredService<ShellController>();
            shell.Start();
            Log.Information("Startup completed in {ElapsedMs} ms", (long)System.Diagnostics.Stopwatch.GetElapsedTime(_startTimestamp).TotalMilliseconds);

            _guard.StartListening(
                command => Dispatcher.BeginInvoke(() => shell.HandleCommand(command)),
                ex => Log.Warning(ex, "Single-instance pipe listener error"));
        }
#pragma warning disable CA1031 // Startup failures are logged and reported instead of crashing silently.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Log.Fatal(ex, "Startup failed");
            MessageBox.Show(
                "HaloDesk could not start. See the log in " + AppPaths.LogsDirectory,
                "HaloDesk",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    /// <inheritdoc />
    protected override void OnExit(ExitEventArgs e)
    {
        _host?.Dispose();
        _guard?.Dispose();
        Log.Information("HaloDesk exited");
        Log.CloseAndFlush();
        base.OnExit(e);
    }
}
