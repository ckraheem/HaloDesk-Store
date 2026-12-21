using System.Security.Cryptography;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Notifications;
using ImageMagick;
using NSubstitute;

namespace HaloDesk.Actions.Tests.FileConvert;

/// <summary>Temp folder, a fake toast service and helpers shared by the conversion tests.</summary>
public abstract class ConversionTestBase : IDisposable
{
    protected ConversionTestBase()
    {
        Dir = Directory.CreateTempSubdirectory("halodesk-convert-").FullName;
        Progress = Substitute.For<IProgressToast>();
        Progress.Cancellation.Returns(CancellationToken.None);
        Toast = Substitute.For<IToastService>();
        Toast.StartProgress(Arg.Any<string>(), Arg.Any<int>()).Returns(Progress);
        Config = Substitute.For<IConfigStore>();
        Config.Settings.Returns(AppSettings.Default);
        Config.Presets.Returns(new Core.Presets.PresetsDocument());
    }

    protected string Dir { get; }

    protected IToastService Toast { get; }

    protected IProgressToast Progress { get; }

    protected IConfigStore Config { get; }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Starts <paramref name="action"/> with progress delivered at once. <see cref="Progress{T}"/> otherwise reports through the
    /// thread pool, and on a machine with few cores the batch ends before the first report arrives.
    /// </summary>
    protected static async Task<ActionResult> WithDirectProgress(Func<Task<ActionResult>> action)
    {
        var previous = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new DirectContext());
        Task<ActionResult> running;
        try
        {
            running = action();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(previous);
        }

        return await running;
    }

    private sealed class DirectContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => d(state);
    }

    protected static ActionContext Selection(params string[] files) => ActionContext.Empty with { SelectedFiles = files };

    protected static Dictionary<string, string> Args(params (string Key, string Value)[] pairs) => pairs.ToDictionary(p => p.Key, p => p.Value);

    protected static string Sha(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    protected string PathIn(string name) => Path.Combine(Dir, name);

    /// <summary>Writes a solid image (format from the extension); <paramref name="transparent"/> gives a blue square on a clear background.</summary>
    protected string CreateImage(string name, uint width, uint height, bool transparent = false)
    {
        var path = PathIn(name);
        using var image = new MagickImage(transparent ? MagickColors.Transparent : MagickColors.OrangeRed, width, height);
        if (transparent)
        {
            image.Draw(new ImageMagick.Drawing.Drawables().FillColor(MagickColors.Blue).Rectangle(width / 4.0, height / 4.0, width / 2.0, height / 2.0));
        }

        image.Write(path);
        return path;
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing && Directory.Exists(Dir))
        {
            Directory.Delete(Dir, recursive: true);
        }
    }
}
