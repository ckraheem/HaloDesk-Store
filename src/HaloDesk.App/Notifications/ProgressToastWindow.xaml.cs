using System.Globalization;
using System.Windows;
using System.Windows.Interop;
using HaloDesk.App.Theming;
using HaloDesk.Platform.Windows.Windowing;

namespace HaloDesk.App.Notifications;

/// <summary>
/// A progress toast with a Cancel button. Non-activating (clicking Cancel does not take focus from the user's window)
/// and absent from the taskbar and Alt+Tab.
/// </summary>
internal sealed partial class ProgressToastWindow : Window
{
    private readonly int _total;

    public ProgressToastWindow(string title, int total, ThemePalette palette)
    {
        _total = Math.Max(1, total);
        InitializeComponent();
        SourceInitialized += (_, _) => WindowInterop.MakeToolWindow(Handle, noActivate: true);
        CancelButton.Click += (_, _) => CancelRequested?.Invoke(this, EventArgs.Empty);

        TitleText.Text = title;
        Bar.Maximum = _total;
        Card.Background = palette.Surface;
        Card.BorderBrush = palette.Border;
        TitleText.Foreground = palette.Text;
        CountText.Foreground = palette.Text;
        Bar.Foreground = palette.Accent;
        Report(0, 0);
    }

    /// <summary>Raised when the user clicks Cancel.</summary>
    public event EventHandler? CancelRequested;

    /// <summary>Gets the native handle, creating it if needed.</summary>
    public nint Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>Updates the bar and the "3 of 20" text.</summary>
    /// <param name="completed">Items finished.</param>
    /// <param name="failed">Items failed so far.</param>
    public void Report(int completed, int failed)
    {
        Bar.Value = completed;
        CountText.Text = failed == 0
            ? string.Create(CultureInfo.CurrentCulture, $"{completed} of {_total}")
            : string.Create(CultureInfo.CurrentCulture, $"{completed} of {_total} ({failed} failed)");
    }

    /// <summary>Shows that cancellation is in progress.</summary>
    public void MarkCancelling()
    {
        CancelButton.IsEnabled = false;
        TitleText.Text += " (cancelling…)";
    }
}
