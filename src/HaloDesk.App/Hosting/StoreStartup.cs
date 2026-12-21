using HaloDesk.Core.Platform;
using Windows.ApplicationModel;

namespace HaloDesk.App.Hosting;

/// <summary>Starts the Store app at sign-in through its startup task, which the user also sees in Task Manager and Windows Settings.</summary>
internal sealed class StoreStartup : IStartupRegistration
{
    /// <summary>The task's name in <c>AppxManifest.xml</c>.</summary>
    public const string TaskId = "HaloDeskStartup";

    /// <inheritdoc />
    public bool IsEnabled => Task.Run(async () => (await StartupTask.GetAsync(TaskId)).State is StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy)
        .GetAwaiter().GetResult();

    /// <inheritdoc />
    public void SetEnabled(bool enabled) => Task.Run(async () =>
    {
        var task = await StartupTask.GetAsync(TaskId);
        if (!enabled)
        {
            task.Disable();
            return;
        }

        var state = await task.RequestEnableAsync();
        if (state is not (StartupTaskState.Enabled or StartupTaskState.EnabledByPolicy))
        {
            // Turned off in Windows: only the user can turn it on again there.
            throw new InvalidOperationException($"Windows did not allow it ({state}). Turn HaloDesk on in Settings > Apps > Startup.");
        }
    }).GetAwaiter().GetResult();
}
