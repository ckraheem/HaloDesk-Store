using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using HaloDesk.Actions.Capture.Imaging;
using HaloDesk.Core.Editing;
using HaloDesk.Core.Files;
using HaloDesk.Core.Imaging;
using HaloDesk.Core.Notifications;
using Microsoft.Extensions.Logging;
using CoreRect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.Actions.Capture.Editor;

/// <summary>
/// The annotation editor's document: undo history, current tool and color, and the Done commands (copy, save, save as,
/// open folder). Mouse handling stays in the window; everything that changes the screenshot goes through here.
/// </summary>
internal sealed partial class EditorViewModel : ObservableObject
{
    /// <summary>Colors offered for shapes, pen and text (red first: the default).</summary>
    public static readonly IReadOnlyList<Color> Swatches =
    [
        Color.FromRgb(0xE8, 0x11, 0x23),
        Color.FromRgb(0xFF, 0xB9, 0x00),
        Color.FromRgb(0x16, 0xC6, 0x0C),
        Color.FromRgb(0x00, 0x78, 0xD4),
        Color.FromRgb(0x00, 0x00, 0x00),
        Color.FromRgb(0xFF, 0xFF, 0xFF),
    ];

    /// <summary>The highlighter color (drawn at <see cref="InkAnnotation.HighlighterOpacity"/>).</summary>
    public static readonly Color HighlighterColor = Color.FromRgb(0xFF, 0xF1, 0x00);

    private readonly UndoHistory<EditorState> _history;
    private readonly SnapServices? _services;
    private readonly ILogger _logger;
    private EditorState? _exportedState;
    private string? _lastSavedPath;
    private (BitmapSource Image, PixelBuffer Pixels)? _pixels;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StatusText))]
    private EditorTool _tool = EditorTool.Arrow;

    [ObservableProperty]
    private Color _color = Swatches[0];

    /// <summary>Initializes a new instance of the <see cref="EditorViewModel"/> class.</summary>
    /// <param name="image">The screenshot (frozen, 96 DPI).</param>
    /// <param name="sourceScale">Display scale of the monitor it came from (1.0 = 100 %), used for default line widths and font size.</param>
    /// <param name="takenAt">Capture time (local), used in file names.</param>
    /// <param name="services">Services; <see langword="null"/> in tests that do not export.</param>
    public EditorViewModel(BitmapSource image, double sourceScale, DateTime takenAt, SnapServices? services)
    {
        _history = new UndoHistory<EditorState>(new EditorState(image, []));
        _history.Changed += (_, _) => OnStateChanged();
        _services = services;
        _logger = services is null ? Microsoft.Extensions.Logging.Abstractions.NullLogger.Instance : services.LoggerFactory.CreateLogger<EditorViewModel>();
        SourceScale = sourceScale > 0 ? sourceScale : 1;
        TakenAt = takenAt;
    }

    /// <summary>Raised when a Done command finished and the editor should close.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>Gets the current state.</summary>
    public EditorState State => _history.Current;

    /// <summary>Gets a value indicating whether there is something to undo.</summary>
    public bool CanUndo => _history.CanUndo;

    /// <summary>Gets a value indicating whether there is something to redo.</summary>
    public bool CanRedo => _history.CanRedo;

    /// <summary>Gets the display scale of the captured monitor.</summary>
    public double SourceScale { get; }

    /// <summary>Gets the capture time.</summary>
    public DateTime TakenAt { get; }

    /// <summary>Gets the stroke width for shapes and the pen, in image pixels.</summary>
    public double StrokeThickness => Math.Max(2, Math.Round(3 * SourceScale));

    /// <summary>Gets the stroke width for arrows, in image pixels.</summary>
    public double ArrowThickness => Math.Max(3, Math.Round(4 * SourceScale));

    /// <summary>Gets the highlighter tip size, in image pixels.</summary>
    public double HighlighterSize => Math.Max(8, Math.Round(18 * SourceScale));

    /// <summary>Gets the text size, in image pixels.</summary>
    public double FontSize => Math.Max(12, Math.Round(20 * SourceScale));

    /// <summary>Gets a value indicating whether the screenshot was edited since it was last copied or saved.</summary>
    public bool HasUnsavedChanges => _history.CanUndo && !ReferenceEquals(_exportedState, State);

    /// <summary>Gets the status line text.</summary>
    public string StatusText => $"{ToolName(Tool)}  ·  {State.Width} × {State.Height}";

    /// <summary>Gets the user-facing name of a tool.</summary>
    /// <param name="tool">Tool.</param>
    /// <returns>The name.</returns>
    public static string ToolName(EditorTool tool) => tool switch
    {
        EditorTool.Crop => "Crop",
        EditorTool.Text => "Text",
        EditorTool.Rectangle => "Rectangle",
        EditorTool.Arrow => "Arrow",
        EditorTool.Ellipse => "Ellipse",
        EditorTool.Pen => "Pen",
        EditorTool.Highlight => "Highlight",
        EditorTool.Blur => "Blur",
        _ => tool.ToString(),
    };

    /// <summary>Adds an annotation.</summary>
    /// <param name="annotation">The annotation.</param>
    public void Add(Annotation annotation) => _history.Push(State with { Annotations = State.Annotations.Add(annotation) });

    /// <summary>Crops to <paramref name="region"/> (image pixels), merging the annotations into the screenshot first.</summary>
    /// <param name="region">Region; clipped to the image.</param>
    /// <returns><see langword="true"/> if the image was cropped.</returns>
    public bool Crop(Int32Rect region)
    {
        if (region.Width < 2 || region.Height < 2)
        {
            return false;
        }

        var cropped = BitmapConversions.Crop(State.Flatten().Image, region);
        if (cropped is null || (cropped.PixelWidth == State.Width && cropped.PixelHeight == State.Height))
        {
            return false;
        }

        _history.Push(new EditorState(cropped, []));
        return true;
    }

    /// <summary>Rotates 90° clockwise, merging the annotations into the screenshot first.</summary>
    public void Rotate() => _history.Push(new EditorState(BitmapConversions.RotateClockwise(State.Flatten().Image), []));

    /// <summary>Builds a pixelate annotation for <paramref name="region"/> from the current screenshot (not other annotations).</summary>
    /// <param name="region">Region in image pixels.</param>
    /// <returns>The annotation, or <see langword="null"/> if the region is outside the image.</returns>
    public PixelateAnnotation? CreatePixelate(Int32Rect region)
    {
        var pixels = PixelsOf(State.Image);
        var target = new CoreRect(region.X, region.Y, region.Width, region.Height).Intersect(pixels.Bounds);
        var patch = Pixelation.Pixelate(pixels, target, Pixelation.BlockSizeFor(SourceScale));
        return patch is null
            ? null
            : new PixelateAnnotation(new Int32Rect(target.Left, target.Top, target.Width, target.Height), BitmapConversions.ToBitmapSource(patch));
    }

    /// <summary>Undoes the last change.</summary>
    /// <returns><see langword="true"/> if something was undone.</returns>
    public bool Undo() => _history.Undo();

    /// <summary>Redoes the last undone change.</summary>
    /// <returns><see langword="true"/> if something was redone.</returns>
    public bool Redo() => _history.Redo();

    /// <summary>Copies the result to the clipboard.</summary>
    /// <param name="close">Whether to close the editor afterwards.</param>
    /// <returns>A task that completes when done.</returns>
    public async Task CopyAsync(bool close)
    {
        var state = State;
        if (await ImageExport.CopyToClipboardAsync(state.Render()).ConfigureAwait(true))
        {
            _exportedState = state;
            Toast("Screenshot copied", ToastKind.Success);
            Finish(close);
        }
        else
        {
            Toast("The clipboard is busy. Try again.", ToastKind.Error);
        }
    }

    /// <summary>Saves the result as PNG under a new name in the screenshot folder.</summary>
    /// <param name="close">Whether to close the editor afterwards.</param>
    public void Save(bool close)
    {
        if (_services is null)
        {
            return;
        }

        var state = State;
        try
        {
            _lastSavedPath = ImageExport.SaveNew(state.Render(), _services.CaptureFolder, TakenAt);
            _exportedState = state;
            LogSaved(_logger, state.Width, state.Height);
            Toast($"Saved {Path.GetFileName(_lastSavedPath)}", ToastKind.Success);
            Finish(close);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            LogSaveFailed(_logger, ex);
            Toast($"Could not save the screenshot: {ex.Message}", ToastKind.Error);
        }
    }

    /// <summary>Asks where to save (PNG or JPEG), then saves.</summary>
    /// <param name="owner">Dialog owner.</param>
    /// <param name="close">Whether to close the editor afterwards.</param>
    public void SaveAs(Window owner, bool close)
    {
        if (_services is null)
        {
            return;
        }

        var folder = _lastSavedPath is null ? _services.CaptureFolder : Path.GetDirectoryName(_lastSavedPath)!;
        var dialog = new Microsoft.Win32.SaveFileDialog
        {
            Title = "Save screenshot",
            Filter = "PNG image (*.png)|*.png|JPEG image (*.jpg)|*.jpg;*.jpeg",
            FileName = Path.GetFileNameWithoutExtension(CaptureNames.FileName(TakenAt, ".png")),
            DefaultExt = ".png",
            AddExtension = true,
            OverwritePrompt = true,
        };

        try
        {
            Directory.CreateDirectory(folder);
            dialog.InitialDirectory = folder;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            // The dialog falls back to its own default folder.
        }

        if (dialog.ShowDialog(owner) != true)
        {
            return;
        }

        var state = State;
        try
        {
            ImageExport.SaveTo(state.Render(), dialog.FileName, _services.Config.Settings.JpegQuality);
            _lastSavedPath = dialog.FileName;
            _exportedState = state;
            LogSaved(_logger, state.Width, state.Height);
            Toast($"Saved {Path.GetFileName(dialog.FileName)}", ToastKind.Success);
            Finish(close);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            LogSaveFailed(_logger, ex);
            Toast($"Could not save the screenshot: {ex.Message}", ToastKind.Error);
        }
    }

    /// <summary>Opens the screenshot folder, with the last saved file selected if there is one.</summary>
    public void OpenFolder()
    {
        if (_services is null)
        {
            return;
        }

        try
        {
            if (_lastSavedPath is not null && File.Exists(_lastSavedPath) && _services.Shell.ShowInFolder([_lastSavedPath]))
            {
                return;
            }

            var folder = _services.CaptureFolder;
            Directory.CreateDirectory(folder);
            _services.Launcher.Start(new Core.Platform.ProcessLaunchRequest(folder, []));
        }
#pragma warning disable CA1031 // Opening a folder is best effort; report and keep the editor open.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Toast($"Could not open the folder: {ex.Message}", ToastKind.Error);
        }
    }

    private PixelBuffer PixelsOf(BitmapSource image)
    {
        if (_pixels is { } cached && ReferenceEquals(cached.Image, image))
        {
            return cached.Pixels;
        }

        var pixels = BitmapConversions.ToPixelBuffer(image);
        _pixels = (image, pixels);
        return pixels;
    }

    private void Finish(bool close)
    {
        if (close)
        {
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Toast(string message, ToastKind kind) => _services?.Toast.Show(message, kind);

    private void OnStateChanged()
    {
        OnPropertyChanged(nameof(State));
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(CanRedo));
        OnPropertyChanged(nameof(StatusText));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Screenshot saved ({Width}×{Height})")]
    private static partial void LogSaved(ILogger logger, int width, int height);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Saving a screenshot failed")]
    private static partial void LogSaveFailed(ILogger logger, Exception ex);
}
