using HaloDesk.App.Theming;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Geometry;
using HaloDesk.Platform.Windows.Windowing;

namespace HaloDesk.App.Execution;

/// <summary>Shows the <see cref="ConfirmBubbleWindow"/> just below the pointer, kept inside that monitor's work area.</summary>
internal sealed class BubbleConfirmationService : IConfirmationService
{
    private const double GapDips = 12;

    private readonly IForegroundCapture _capture;
    private readonly IFocusService _focus;
    private readonly IConfigStore _config;

    public BubbleConfirmationService(IForegroundCapture capture, IFocusService focus, IConfigStore config)
    {
        _capture = capture;
        _focus = focus;
        _config = config;
    }

    /// <inheritdoc />
    public Task<bool> ConfirmAsync(ConfirmationPrompt prompt)
    {
        var window = new ConfirmBubbleWindow(prompt, ThemePalette.Resolve(_config.Settings));
        var size = window.MeasureContent();

        var cursor = _capture.GetCursorPosition();
        var (workArea, dpi) = _capture.GetMonitor(cursor);
        var width = OverlayPlacement.DipsToPixels(size.Width, dpi);
        var height = OverlayPlacement.DipsToPixels(size.Height, dpi);
        var gap = OverlayPlacement.DipsToPixels(GapDips, dpi);

        // Below the pointer, or above it when there is no room underneath.
        var top = cursor.Y + gap + height <= workArea.Bottom ? cursor.Y + gap : cursor.Y - gap - height;
        var left = Math.Clamp(cursor.X - (width / 2), workArea.Left, Math.Max(workArea.Left, workArea.Right - width));
        top = Math.Clamp(top, workArea.Top, Math.Max(workArea.Top, workArea.Bottom - height));

        window.ShowAt(new Rect(left, top, width, height));
        _focus.BringToForeground(window.Handle);
        return window.Answered;
    }
}
