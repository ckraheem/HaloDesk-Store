using System.IO;
using Serilog;
using Serilog.Events;

namespace HaloDesk.App.Hosting;

/// <summary>Serilog configuration: rolling daily file in <c>%LocalAppData%\HaloDesk\logs</c>, kept for 14 days.</summary>
internal static class AppLogging
{
    /// <summary>Creates the process-wide logger.</summary>
    /// <returns>The logger.</returns>
    public static Serilog.ILogger CreateLogger()
    {
        Directory.CreateDirectory(AppPaths.LogsDirectory);
        return new LoggerConfiguration()
#if DEBUG
            .MinimumLevel.Debug()
#else
            .MinimumLevel.Information()
#endif
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                Path.Combine(AppPaths.LogsDirectory, "halodesk-.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                formatProvider: System.Globalization.CultureInfo.InvariantCulture,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}
