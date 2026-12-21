namespace HaloDesk.Core.Actions;

/// <summary>The outcome of running an action.</summary>
/// <param name="Success">Whether the action succeeded.</param>
/// <param name="Message">Optional user-facing message shown in a toast.</param>
/// <param name="OutputPath">Optional path of a produced file.</param>
public sealed record ActionResult(bool Success, string? Message = null, string? OutputPath = null)
{
    /// <summary>Gets a silent success.</summary>
    public static ActionResult Ok { get; } = new(true);

    /// <summary>Creates a failed result.</summary>
    /// <param name="message">User-facing reason.</param>
    /// <returns>The result.</returns>
    public static ActionResult Fail(string message) => new(false, message);
}
