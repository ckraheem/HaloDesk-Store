using HaloDesk.Core.Actions;
using HaloDesk.Core.Platform;

namespace HaloDesk.Actions.Builtin;

/// <summary><c>launch.url</c>: opens an <c>http</c> or <c>https</c> URL in the default browser. Args: <c>url</c>.</summary>
public sealed class LaunchUrlAction : IRadialAction
{
    private readonly IProcessLauncher _launcher;

    /// <summary>Initializes a new instance of the <see cref="LaunchUrlAction"/> class.</summary>
    /// <param name="launcher">Process launcher.</param>
    public LaunchUrlAction(IProcessLauncher launcher) => _launcher = launcher;

    /// <inheritdoc />
    public string Id => "launch.url";

    /// <inheritdoc />
    public string Title => "Open website";

    /// <inheritdoc />
    public string Icon => "\uE774";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            var raw = ActionArgs.Get(args, "url");
            if (raw is null || !Uri.TryCreate(raw.Trim(), UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                // Only web URLs: other schemes (file:, ms-settings:, custom protocol handlers) can run arbitrary programs.
                return Task.FromResult(ActionResult.Fail("This slice needs an http or https URL."));
            }

            _launcher.Start(new ProcessLaunchRequest(uri.AbsoluteUri, []));
            return Task.FromResult(ActionResult.Ok);
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromResult(ActionResult.Fail($"Could not open the URL: {ex.Message}"));
        }
    }
}
