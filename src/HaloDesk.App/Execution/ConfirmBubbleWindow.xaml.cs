using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using HaloDesk.App.Theming;
using HaloDesk.Core.Actions;
using HaloDesk.Platform.Windows.Windowing;

namespace HaloDesk.App.Execution;

/// <summary>
/// The small confirm bubble shown near the pointer before a side-effecting action runs (AGENTS.md §7). Enter runs, Esc,
/// Cancel or clicking elsewhere cancels. View only: <see cref="BubbleConfirmationService"/> owns the decision.
/// </summary>
internal sealed partial class ConfirmBubbleWindow : Window
{
    private static readonly Brush ShieldBrush = Frozen(Color.FromRgb(0xF7, 0xB5, 0x00));
    private readonly TaskCompletionSource<bool> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Core.Geometry.Rect _bounds;

    public ConfirmBubbleWindow(ConfirmationPrompt prompt, ThemePalette palette)
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowInterop.MakeToolWindow(Handle);
        DpiChanged += (_, _) => WindowInterop.SetBounds(Handle, _bounds);
        Deactivated += (_, _) => Answer(false);
        Closed += (_, _) => _answer.TrySetResult(false);

        TitleText.Text = prompt.Title;
        DetailText.Text = prompt.Detail ?? string.Empty;
        DetailBox.Visibility = string.IsNullOrEmpty(prompt.Detail) ? Visibility.Collapsed : Visibility.Visible;
        ElevatedNote.Visibility = prompt.Elevated ? Visibility.Visible : Visibility.Collapsed;
        Glyph.Text = prompt.Elevated ? "" : "";
        Glyph.Foreground = prompt.Elevated ? ShieldBrush : palette.Accent;
        RunButton.Content = prompt.Elevated ? "Run as administrator" : "Run";

        Card.Background = palette.Surface;
        Card.BorderBrush = palette.Border;
        DetailBox.Background = palette.SurfaceAlt;
        TitleText.Foreground = DetailText.Foreground = ElevatedNote.Foreground = palette.Text;
        RunButton.Background = palette.Accent;
        RunButton.BorderBrush = palette.Accent;
        RunButton.Foreground = palette.IsLight ? Brushes.White : Brushes.Black;
        CancelButton.Background = palette.SurfaceAlt;
        CancelButton.BorderBrush = palette.Border;
        CancelButton.Foreground = palette.Text;
    }

    /// <summary>Gets the native handle, creating it if needed.</summary>
    public nint Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>Gets the user's answer.</summary>
    public Task<bool> Answered => _answer.Task;

    /// <summary>Measures the bubble.</summary>
    /// <returns>Desired size in DIPs.</returns>
    public Size MeasureContent()
    {
        var content = (FrameworkElement)Content;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Width = content.DesiredSize.Width;
        Height = content.DesiredSize.Height;
        return content.DesiredSize;
    }

    /// <summary>Shows the bubble at <paramref name="bounds"/> (physical pixels) and focuses Run.</summary>
    /// <param name="bounds">Bounds.</param>
    public void ShowAt(Core.Geometry.Rect bounds)
    {
        _bounds = bounds;
        WindowInterop.SetBounds(Handle, bounds);
        Show();
        WindowInterop.SetBounds(Handle, bounds);
        Activate();
        RunButton.Focus();
    }

    private static SolidColorBrush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }

    private void OnRunClick(object sender, RoutedEventArgs e) => Answer(true);

    private void OnCancelClick(object sender, RoutedEventArgs e) => Answer(false);

    private void Answer(bool run)
    {
        if (_answer.TrySetResult(run))
        {
            Close();
        }
    }
}
