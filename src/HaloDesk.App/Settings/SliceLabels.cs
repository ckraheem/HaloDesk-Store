using System.Globalization;
using System.Windows.Data;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>
/// What a slice looks like in the editor: its own title and icon, or else the action's (as the ring shows it). Set
/// <see cref="Registry"/> once; the converters below use it.
/// </summary>
internal static class SliceLabels
{
    private const string SubmenuIcon = "";
    private const string ProviderIcon = "";
    private const string UnknownIcon = "";

    /// <summary>Gets or sets the action registry used to look up default titles and icons.</summary>
    public static IActionRegistry? Registry { get; set; }

    /// <summary>Gets the title the ring shows for a slice.</summary>
    /// <param name="title">Slice title.</param>
    /// <param name="actionId">Action id.</param>
    /// <param name="kind">Kind.</param>
    /// <param name="provider">Provider id.</param>
    /// <returns>The title.</returns>
    public static string Title(string? title, string? actionId, SliceKind kind, string? provider)
    {
        if (!string.IsNullOrEmpty(title))
        {
            return title;
        }

        return kind switch
        {
            SliceKind.Submenu => "Submenu",
            SliceKind.Provider => provider switch
            {
                "clipboard.history" => "Clipboard history",
                "image.presets" => "Your presets",
                _ => provider ?? "Provider",
            },
            _ => Registry is not null && actionId is { Length: > 0 } && Registry.TryGet(actionId, out var action) ? action.Title : actionId ?? "?",
        };
    }

    /// <summary>Gets the icon the ring shows for a slice.</summary>
    /// <param name="icon">Slice icon.</param>
    /// <param name="actionId">Action id.</param>
    /// <param name="kind">Kind.</param>
    /// <returns>The glyph.</returns>
    public static string Icon(string? icon, string? actionId, SliceKind kind)
    {
        if (!string.IsNullOrEmpty(icon))
        {
            return icon;
        }

        return kind switch
        {
            SliceKind.Submenu => SubmenuIcon,
            SliceKind.Provider => ProviderIcon,
            _ => Registry is not null && actionId is { Length: > 0 } && Registry.TryGet(actionId, out var action) ? action.Icon : UnknownIcon,
        };
    }

    /// <summary>Gets a value indicating whether the slice's action exists.</summary>
    /// <param name="slice">Slice.</param>
    /// <returns><see langword="false"/> for an action slice whose id is not registered.</returns>
    public static bool IsKnown(SliceDraft slice) =>
        slice.Kind != SliceKind.Action || Registry is null || Registry.TryGet(slice.ActionId, out _);
}

/// <summary>MultiBinding converter: [Title, ActionId, Kind, Provider] → displayed title.</summary>
internal sealed class SliceTitleConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        SliceLabels.Title(values[0] as string, values[1] as string, values[2] is SliceKind k ? k : SliceKind.Action, values[3] as string);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>MultiBinding converter: [Icon, ActionId, Kind] → displayed glyph.</summary>
internal sealed class SliceIconConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        SliceLabels.Icon(values[0] as string, values[1] as string, values[2] is SliceKind k ? k : SliceKind.Action);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
