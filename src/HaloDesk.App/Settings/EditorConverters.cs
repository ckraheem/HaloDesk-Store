using System.Globalization;
using System.Windows;
using System.Windows.Data;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>Shows a slice's details only for its kind.</summary>
internal sealed class KindVisibilityConverter : IValueConverter
{
    private readonly SliceKind _kind;

    private KindVisibilityConverter(SliceKind kind) => _kind = kind;

    public static KindVisibilityConverter Action { get; } = new(SliceKind.Action);

    public static KindVisibilityConverter Submenu { get; } = new(SliceKind.Submenu);

    public static KindVisibilityConverter Provider { get; } = new(SliceKind.Provider);

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is SliceKind kind && kind == _kind ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Shows an icon glyph as its code point, e.g. <c></c>, the way rings.json writes it.</summary>
internal sealed class GlyphCodeConverter : IValueConverter
{
    public static GlyphCodeConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string { Length: > 0 } text
            ? string.Concat(text.Select(c => c < 0x80 ? c.ToString() : string.Create(CultureInfo.InvariantCulture, $"\\u{(int)c:X4}")))
            : "(action's icon)";

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
