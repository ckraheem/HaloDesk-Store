using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace HaloDesk.Actions.Viewer;

/// <summary>Colors and flat toolbar buttons for the viewer, in light and dark.</summary>
internal sealed class ViewerPalette
{
    private ViewerPalette(string window, string toolbar, string border, string text, string muted, string hover, string accent, string onAccent)
    {
        Window = Freeze(window);
        Toolbar = Freeze(toolbar);
        Border = Freeze(border);
        Text = Freeze(text);
        Muted = Freeze(muted);
        Hover = Freeze(hover);
        Accent = Freeze(accent);
        OnAccent = Freeze(onAccent);
    }

    public static ViewerPalette Light { get; } = new("#FBFBFB", "#F3F3F3", "#E0E0E0", "#1B1B1B", "#6B6B6B", "#E6E6E6", "#0067C0", "#FFFFFF");

    public static ViewerPalette Dark { get; } = new("#202020", "#2B2B2B", "#3A3A3A", "#F0F0F0", "#9A9A9A", "#383838", "#4CC2FF", "#000000");

    public Brush Window { get; }

    public Brush Toolbar { get; }

    public Brush Border { get; }

    public Brush Text { get; }

    public Brush Muted { get; }

    public Brush Hover { get; }

    public Brush Accent { get; }

    public Brush OnAccent { get; }

    /// <summary>A flat toggle: accent-filled while checked.</summary>
    public static ToggleButton Chip(ViewerPalette palette, string label, string tooltip)
    {
        var button = new ToggleButton { Content = label, ToolTip = tooltip };
        Style(button, palette, checkable: true);
        return button;
    }

    /// <summary>A flat push button.</summary>
    public static Button Button(ViewerPalette palette, string label, string tooltip)
    {
        var button = new Button { Content = label, ToolTip = tooltip };
        Style(button, palette, checkable: false);
        return button;
    }

    private static void Style(ButtonBase button, ViewerPalette palette, bool checkable)
    {
        var border = new FrameworkElementFactory(typeof(Border));
        border.Name = "Chrome";
        border.SetValue(System.Windows.Controls.Border.CornerRadiusProperty, new CornerRadius(4));
        border.SetValue(System.Windows.Controls.Border.PaddingProperty, new Thickness(10, 4, 10, 4));
        border.SetValue(System.Windows.Controls.Border.BackgroundProperty, Brushes.Transparent);
        var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
        presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
        border.AppendChild(presenter);

        var template = new ControlTemplate(button.GetType()) { VisualTree = border };
        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(System.Windows.Controls.Border.BackgroundProperty, palette.Hover, "Chrome"));
        template.Triggers.Add(hover);
        if (checkable)
        {
            var on = new Trigger { Property = ToggleButton.IsCheckedProperty, Value = true };
            on.Setters.Add(new Setter(System.Windows.Controls.Border.BackgroundProperty, palette.Accent, "Chrome"));
            on.Setters.Add(new Setter(System.Windows.Documents.TextElement.ForegroundProperty, palette.OnAccent, "Chrome"));
            template.Triggers.Add(on);
        }

        // In a style, not on the button: a value set on the button itself would win over the trigger's color for the checked state.
        var style = new Style(button.GetType());
        style.Setters.Add(new Setter(Control.ForegroundProperty, palette.Text));
        style.Setters.Add(new Setter(Control.TemplateProperty, template));
        button.Style = style;
        button.Margin = new Thickness(2, 0, 2, 0);
        button.Cursor = Cursors.Hand;
        button.Focusable = false;
    }

    private static SolidColorBrush Freeze(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }
}
