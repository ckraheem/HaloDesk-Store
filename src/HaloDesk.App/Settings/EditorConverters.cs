using System.Globalization;
using System.Windows;
using System.Windows.Controls;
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

/// <summary>Shows a ring or app under the name people know it by.</summary>
internal sealed class RingWordConverter : IValueConverter
{
    /// <summary>Gets or sets what is named: <c>Ring</c> or <c>App</c>.</summary>
    public string Kind { get; set; } = "Ring";

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is not string text ? string.Empty : Kind == "App" ? RingWords.App(text) : RingWords.Ring(text);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Visible when there is text.</summary>
internal sealed class HasTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Picks the input that suits a setting.</summary>
internal sealed class FieldTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Leave { get; set; }

    public DataTemplate? LongText { get; set; }

    public DataTemplate? Lines { get; set; }

    public DataTemplate? Choice { get; set; }

    public DataTemplate? App { get; set; }

    public DataTemplate? Path { get; set; }

    public override DataTemplate? SelectTemplate(object item, DependencyObject container) => (item as FieldDraft)?.Field.Kind switch
    {
        FieldKind.LongText => LongText,
        FieldKind.Choice or FieldKind.Number => Choice,
        FieldKind.App => App,
        FieldKind.FileOrFolder => Path,
        FieldKind.Website => Leave,
        FieldKind.Lines => Lines,
        _ => base.SelectTemplate(item, container),
    };
}
