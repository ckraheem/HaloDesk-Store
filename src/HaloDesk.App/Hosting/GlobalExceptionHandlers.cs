using System.Windows;
using System.Windows.Threading;
using Serilog;

namespace HaloDesk.App.Hosting;

/// <summary>Last-chance handlers: log and keep running wherever the runtime allows it (AGENTS.md §8).</summary>
internal static class GlobalExceptionHandlers
{
    /// <summary>Installs the handlers.</summary>
    /// <param name="app">The application.</param>
    public static void Install(Application app)
    {
        app.DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unhandled UI exception; continuing");
        e.Handled = true;
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        // A background-thread exception cannot be recovered by the runtime; make sure it reaches the log.
        Log.Fatal(e.ExceptionObject as Exception, "Unhandled exception (terminating: {IsTerminating})", e.IsTerminating);
        Log.CloseAndFlush();
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        Log.Error(e.Exception, "Unobserved task exception; continuing");
        e.SetObserved();
    }
}
