using HaloDesk.Core.Actions;
using HaloDesk.Core.Rings;

namespace HaloDesk.App.Overlay;

/// <summary>One slice slot: a resolved action, a nested ring, or a disabled placeholder that keeps the ring's geometry stable.</summary>
/// <param name="Index">1-based position (the keyboard shortcut).</param>
/// <param name="Title">Display title.</param>
/// <param name="Icon">Segoe Fluent Icons glyph.</param>
/// <param name="Item">Ring item definition.</param>
/// <param name="Action">Resolved action, or <see langword="null"/> for a nested ring or placeholder.</param>
/// <param name="IsEnabled">False for a placeholder whose action is unknown or cannot run in this context.</param>
/// <param name="Provider">The provider that generated this slice, if any (used for pinning).</param>
internal sealed record SliceViewModel(
    int Index,
    string Title,
    string Icon,
    RingItem Item,
    IRadialAction? Action,
    bool IsEnabled = true,
    IRingItemProvider? Provider = null)
{
    public bool IsSubmenu => IsEnabled && Item.IsSubmenu;

    public bool IsPinnable => Provider is IPinnableRingItemProvider;

    public string ToolTip => IsPinnable
        ? $"{Index}  {Item.Description ?? Title}\n\nShift+{Index} pins or unpins"
        : $"{Index}  {Item.Description ?? Title}";
}
