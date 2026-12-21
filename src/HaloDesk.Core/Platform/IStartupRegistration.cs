namespace HaloDesk.Core.Platform;

/// <summary>Starts HaloDesk when the user signs in (HKCU <c>…\CurrentVersion\Run</c>). Off unless the user turns it on.</summary>
public interface IStartupRegistration
{
    /// <summary>Gets a value indicating whether HaloDesk is registered to start at sign-in (with its current path).</summary>
    bool IsEnabled { get; }

    /// <summary>Registers or unregisters HaloDesk.</summary>
    /// <param name="enabled">Whether to start at sign-in.</param>
    void SetEnabled(bool enabled);
}
