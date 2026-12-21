using HaloDesk.Core.Platform;
using Microsoft.Win32;

namespace HaloDesk.Platform.Windows.Shell;

/// <summary>Run at login through <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> (per user; no admin rights needed).</summary>
public sealed class StartupRegistration : IStartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "HaloDesk";

    private readonly string _command;

    /// <summary>Initializes a new instance of the <see cref="StartupRegistration"/> class for the running executable.</summary>
    public StartupRegistration()
        : this(Environment.ProcessPath ?? throw new InvalidOperationException("The HaloDesk executable path is unknown."))
    {
    }

    /// <summary>Initializes a new instance of the <see cref="StartupRegistration"/> class.</summary>
    /// <param name="executablePath">Executable to start.</param>
    public StartupRegistration(string executablePath) => _command = $"\"{executablePath}\"";

    /// <inheritdoc />
    public bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(ValueName) is string value && string.Equals(value, _command, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <inheritdoc />
    public void SetEnabled(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey, writable: true);
        if (enabled)
        {
            key.SetValue(ValueName, _command, RegistryValueKind.String);
        }
        else
        {
            key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
    }
}
