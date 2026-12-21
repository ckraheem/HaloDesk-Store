using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using HaloDesk.App.Theming;
using HaloDesk.Core.Notifications;
using HaloDesk.Platform.Windows.Windowing;

namespace HaloDesk.App.Notifications;

/// <summary>A small non-activating, click-through toast. Created once and reused.</summary>
internal sealed partial class ToastWindow : Window
{
    private static readonly SolidColorBrush ErrorBrush = CreateFrozen(Color.FromRgb(0xC4, 0x2B, 0x1C));
    private static readonly SolidColorBrush SuccessBrush = CreateFrozen(Color.FromRgb(0x0F, 0x7B, 0x0F));

    public ToastWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => WindowInterop.MakeToolWindow(Handle, noActivate: true);
    }

    /// <summary>Gets the native handle, creating it if needed.</summary>
    public nint Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>Fills the toast and returns its desired size in DIPs.</summary>
    /// <param name="message">Text.</param>
    /// <param name="kind">Style.</param>
    /// <param name="palette">Theme.</param>
    /// <returns>Desired size in DIPs.</returns>
    public Size Prepare(string message, ToastKind kind, ThemePalette palette)
    {
        Message.Text = message;
        Message.Foreground = palette.Text;
        Card.Background = palette.Surface;
        Card.BorderBrush = palette.Border;
        (Glyph.Text, Glyph.Foreground) = kind switch
        {
            ToastKind.Error => ("\uEA39", (Brush)ErrorBrush),
            ToastKind.Success => ("\uE73E", palette.IsLight ? SuccessBrush : palette.Accent),
            _ => ("\uE946", palette.Accent),
        };

        var content = (FrameworkElement)Content;
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        return content.DesiredSize;
    }

    private static SolidColorBrush CreateFrozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
