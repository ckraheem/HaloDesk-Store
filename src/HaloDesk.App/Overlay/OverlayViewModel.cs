using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Focus;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Search;
using Microsoft.Extensions.Logging;

namespace HaloDesk.App.Overlay;

/// <summary>State of the open ring: the current level, its slices, navigation between levels and type-to-search.</summary>
internal sealed partial class OverlayViewModel : ObservableObject
{
    private const string SubmenuIcon = "\uE712";
    private const string UnavailableIcon = "\uE711";
    private const string EmptyIcon = "\uE8C8";
    private const string EmptyTitle = "Empty";

    private readonly IActionRegistry _registry;
    private readonly ILogger<OverlayViewModel> _logger;
    private readonly IReadOnlyList<IRingItemProvider> _providers;
    private readonly Stack<(string Title, IReadOnlyList<RingItem> Items)> _parents = new();

    [ObservableProperty]
    private string _levelTitle = string.Empty;

    [ObservableProperty]
    private IReadOnlyList<SliceViewModel> _slices = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSearching))]
    private string _searchText = string.Empty;

    private RingsDocument? _rings;
    private string _contextTitle = string.Empty;

    public OverlayViewModel(IActionRegistry registry, IEnumerable<IRingItemProvider> providers, IFocusTimer focus, ILogger<OverlayViewModel> logger)
    {
        Focus = focus;
        _registry = registry;
        _providers = providers.ToList();
        _logger = logger;
    }

    /// <summary>Raised when a slice with an action is picked.</summary>
    public event EventHandler<SliceViewModel>? ActionRequested;

    /// <summary>Gets the context captured before the ring opened.</summary>
    public ActionContext Context { get; private set; } = ActionContext.Empty;

    /// <summary>Gets the Focus Dial timer, whose remaining time the center button shows while a session runs.</summary>
    public IFocusTimer Focus { get; }

    /// <summary>Gets a value indicating whether a nested ring is open.</summary>
    public bool CanGoBack => !IsSearching && _parents.Count > 0;

    /// <summary>Gets how many levels deep the open ring is (0 at the top), so the view can animate in or out.</summary>
    public int Depth => _parents.Count;

    /// <summary>Gets the center's main line when no slice is aimed at: the search, the nested ring, or what the ring acts on.</summary>
    public string CenterTitle => IsSearching ? SearchText : _parents.Count > 0 ? LevelTitle : _contextTitle;

    /// <summary>Gets the center's small line when no slice is aimed at.</summary>
    public string CenterHint => IsSearching
        ? (Slices.Count == 0 ? "No match" : "Enter runs 1")
        : _parents.Count > 0 ? "Backspace goes back" : "Esc to close";

    /// <summary>Gets a value indicating whether the slices are search results.</summary>
    public bool IsSearching => SearchText.Length > 0;

    private (string Title, IReadOnlyList<RingItem> Items) Current { get; set; } = (string.Empty, []);

    /// <summary>Opens <paramref name="ring"/> at its top level for <paramref name="context"/>.</summary>
    /// <param name="ring">Ring definition.</param>
    /// <param name="context">Captured context.</param>
    /// <param name="rings">All rings, searched when the user types.</param>
    public void Load(RingDefinition ring, ActionContext context, RingsDocument rings)
    {
        Context = context;
        _rings = rings;
        _contextTitle = RingLabels.ContextTitle(RingLabels.SelectionSummary(context.SelectedFiles, Directory.Exists), ring.Name, context.ForegroundProcessName);
        _parents.Clear();
        SearchText = string.Empty;
        ShowLevel(ring.Name, ring.Items);
    }

    /// <summary>Picks the slice with the given 1-based index.</summary>
    /// <param name="index">1-based index.</param>
    /// <returns><see langword="true"/> if a slice was picked.</returns>
    public bool InvokeIndex(int index)
    {
        var slice = Slices.FirstOrDefault(s => s.Index == index);
        if (slice is null)
        {
            return false;
        }

        Invoke(slice);
        return true;
    }

    /// <summary>Pins or unpins the provider entry in slot <paramref name="index"/> (Shift+number) and refreshes the ring.</summary>
    /// <param name="index">1-based slot.</param>
    /// <returns><see langword="true"/> if the slot held a pinnable entry.</returns>
    public bool TogglePin(int index)
    {
        var slice = Slices.FirstOrDefault(s => s.Index == index);
        if (slice?.Provider is not IPinnableRingItemProvider pinnable || pinnable.TogglePin(slice.Item) is null)
        {
            return false;
        }

        ShowLevel(Current.Title, Current.Items);
        return true;
    }

    /// <summary>Picks the first enabled slice (Enter while searching).</summary>
    /// <returns><see langword="true"/> if a slice was picked.</returns>
    public bool InvokeFirst()
    {
        var slice = Slices.FirstOrDefault(s => s.IsEnabled);
        if (slice is null)
        {
            return false;
        }

        Invoke(slice);
        return true;
    }

    /// <summary>Adds typed text to the search and shows the matching slices.</summary>
    /// <param name="text">Typed text.</param>
    public void AppendSearch(string text)
    {
        SearchText += text;
        ShowSearchResults();
    }

    /// <summary>Removes the last search character; an empty search returns to the ring.</summary>
    /// <returns><see langword="true"/> if a search was active.</returns>
    public bool BackspaceSearch()
    {
        if (!IsSearching)
        {
            return false;
        }

        SearchText = SearchText[..^1];
        if (IsSearching)
        {
            ShowSearchResults();
        }
        else
        {
            ShowLevel(Current.Title, Current.Items);
        }

        return true;
    }

    /// <summary>Leaves search mode and returns to the ring.</summary>
    /// <returns><see langword="true"/> if a search was active.</returns>
    public bool ClearSearch()
    {
        if (!IsSearching)
        {
            return false;
        }

        SearchText = string.Empty;
        ShowLevel(Current.Title, Current.Items);
        return true;
    }

    /// <summary>Goes up one ring level.</summary>
    /// <returns><see langword="true"/> if there was a parent level.</returns>
    public bool GoBack()
    {
        if (IsSearching || !_parents.TryPop(out var parent))
        {
            return false;
        }

        ShowLevel(parent.Title, parent.Items);
        return true;
    }

    [RelayCommand]
    private void Invoke(SliceViewModel? slice)
    {
        if (slice is null || !slice.IsEnabled)
        {
            return;
        }

        if (slice.IsSubmenu)
        {
            _parents.Push(Current);
            ShowLevel(slice.Title, slice.Item.Items ?? []);
            return;
        }

        if (slice.Action is not null)
        {
            ActionRequested?.Invoke(this, slice);
        }
    }

    private void ShowSearchResults()
    {
        var results = _rings is null ? [] : ActionSearch.Search(SearchText, _rings, _registry);
        LevelTitle = "Search";
        Slices = BuildSlices(results);
    }

    private void ShowLevel(string title, IReadOnlyList<RingItem> items)
    {
        Current = (title, items);
        LevelTitle = title;
        Slices = BuildSlices(items);
    }

    private List<SliceViewModel> BuildSlices(IReadOnlyList<RingItem> items)
    {
        var slices = new List<SliceViewModel>(RingDefinition.MaxItems);
        foreach (var item in items)
        {
            if (slices.Count >= RingDefinition.MaxItems)
            {
                break;
            }

            if (item.IsProvider)
            {
                AddProviderSlices(slices, item);
                continue;
            }

            AddSlice(slices, item, provider: null);
        }

        return slices;
    }

    /// <summary>
    /// Fills a provider's slots. Slots the provider cannot fill (for example a short clipboard history) become empty
    /// placeholders so the rest of the ring keeps its positions.
    /// </summary>
    private void AddProviderSlices(List<SliceViewModel> slices, RingItem item)
    {
        var slots = Math.Min(ConfigParser.ProviderSlots(item), RingDefinition.MaxItems - slices.Count);
        var provider = _providers.FirstOrDefault(p => string.Equals(p.Id, item.Provider, StringComparison.OrdinalIgnoreCase));
        IReadOnlyList<RingItem> generated = [];
        if (provider is null)
        {
            LogUnknownProvider(_logger, item.Provider);
        }
        else
        {
            try
            {
                generated = provider.GetItems(Context, slots);
            }
#pragma warning disable CA1031 // A failing provider leaves empty slots instead of breaking the ring.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                LogProviderFailed(_logger, ex, provider.Id);
            }
        }

        for (var k = 0; k < slots; k++)
        {
            if (k < generated.Count)
            {
                AddSlice(slices, generated[k], provider);
            }
            else
            {
                var empty = new RingItem(EmptyTitle, EmptyIcon, null, Description: "Nothing here yet");
                slices.Add(new SliceViewModel(slices.Count + 1, EmptyTitle, EmptyIcon, empty, null, IsEnabled: false));
            }
        }
    }

    private void AddSlice(List<SliceViewModel> slices, RingItem item, IRingItemProvider? provider)
    {
        // Every definition slot gets a slice. One that cannot run becomes a disabled placeholder instead of
        // disappearing, so its neighbours never move (stable positions for muscle memory).
        var index = slices.Count + 1;
        if (item.IsSubmenu)
        {
            slices.Add(new SliceViewModel(index, item.Title ?? "More", item.Icon ?? SubmenuIcon, item, null));
            return;
        }

        if (item.ActionId is null || !_registry.TryGet(item.ActionId, out var action))
        {
            LogUnknownAction(_logger, item.ActionId);
            slices.Add(new SliceViewModel(index, item.Title ?? item.ActionId ?? "?", item.Icon ?? UnavailableIcon, item, null, IsEnabled: false));
            return;
        }

        slices.Add(new SliceViewModel(index, item.Title ?? action.Title, item.Icon ?? action.Icon, item, action, SafeCanExecute(action), provider));
    }

    private bool SafeCanExecute(IRadialAction action)
    {
        try
        {
            return action.CanExecute(Context);
        }
#pragma warning disable CA1031 // A misbehaving plugin hides its slice instead of breaking the ring.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            LogCanExecuteFailed(_logger, ex, action.Id);
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ring item refers to unknown action {ActionId}")]
    private static partial void LogUnknownAction(ILogger logger, string? actionId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ring item refers to unknown provider {Provider}")]
    private static partial void LogUnknownProvider(ILogger logger, string? provider);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Provider {Provider} failed")]
    private static partial void LogProviderFailed(ILogger logger, Exception ex, string provider);

    [LoggerMessage(Level = LogLevel.Warning, Message = "CanExecute threw for {ActionId}")]
    private static partial void LogCanExecuteFailed(ILogger logger, Exception ex, string actionId);
}
