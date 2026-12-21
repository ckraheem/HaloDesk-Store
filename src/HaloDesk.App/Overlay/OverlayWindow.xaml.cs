using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using HaloDesk.App.Theming;
using HaloDesk.Core.Focus;
using HaloDesk.Platform.Windows.Windowing;
using HaloDesk.UI.Rings;
using CoreRect = HaloDesk.Core.Geometry.Rect;

namespace HaloDesk.App.Overlay;

/// <summary>
/// The transparent topmost window hosting the ring (<see cref="HaloRing"/>). Created once at startup and only shown or hidden
/// afterwards. Code-behind is limited to view concerns: placement, animation, pointer tracking and key routing.
/// </summary>
internal sealed partial class OverlayWindow : Window
{
    /// <summary>Window size in DIPs (ring, pop-out, orbit and shadow).</summary>
    public const double SizeDips = HaloRing.Size;

    private static readonly Duration OpenDuration = new(TimeSpan.FromMilliseconds(130));
    private static readonly Duration LevelDuration = new(TimeSpan.FromMilliseconds(170));
    private static readonly Color BreakColor = Color.FromRgb(0x16, 0xC6, 0x0C);

    private readonly OverlayViewModel _viewModel;
    private readonly Func<Core.Geometry.Point> _cursor;
    private readonly System.Windows.Threading.DispatcherTimer _focusTick = new() { Interval = TimeSpan.FromSeconds(1) };
    private ThemePalette _palette = ThemePalette.Light;
    private IReadOnlyList<SliceViewModel>? _builtSlices;
    private CoreRect _targetBounds;
    private bool _animate;
    private bool _tracking;
    private int _builtDepth;
    private Point _lastPointer = new(double.NaN, double.NaN);
    private bool _keyboardDriven;

    public OverlayWindow(OverlayViewModel viewModel, Func<Core.Geometry.Point> cursor)
    {
        _viewModel = viewModel;
        _cursor = cursor;
        InitializeComponent();
        DataContext = viewModel;

        SourceInitialized += (_, _) => WindowInterop.MakeToolWindow(Handle);
        DpiChanged += (_, _) => ReapplyBounds();
        PreviewKeyDown += OnPreviewKeyDown;
        PreviewTextInput += OnPreviewTextInput;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        _focusTick.Tick += (_, _) => UpdateFocus();
        _viewModel.Focus.Changed += (_, _) => Dispatcher.BeginInvoke(() =>
        {
            if (IsShown)
            {
                UpdateFocus();
            }
        });

        Ring.SetColors(_palette.RingColors);
        Ring.SliceInvoked += (_, slot) => InvokeSlot(slot);
        Ring.CenterInvoked += (_, _) => OnCenterInvoked();
        RebuildRing();
    }

    /// <summary>Raised when the user dismisses the ring (Esc, or the center at the top level).</summary>
    public event EventHandler? DismissRequested;

    /// <summary>Gets the native handle, creating it if needed.</summary>
    public nint Handle => new WindowInteropHelper(this).EnsureHandle();

    /// <summary>Gets a value indicating whether the overlay is currently shown to the user.</summary>
    public bool IsShown { get; private set; }

    /// <summary>Gets or sets a value indicating whether a gesture is running: the ring then follows the pointer's direction at any distance.</summary>
    public bool GestureActive { get; set; }

    /// <summary>Shows the ring at <paramref name="bounds"/> (physical pixels).</summary>
    /// <param name="bounds">Window bounds in physical pixels.</param>
    /// <param name="palette">Theme.</param>
    /// <param name="animate">Whether to play the open animations.</param>
    /// <param name="activate">Whether to take keyboard focus (false only for warm-up).</param>
    public void ShowAt(CoreRect bounds, ThemePalette palette, bool animate, bool activate = true)
    {
        _targetBounds = bounds;
        _animate = animate;
        Ring.Animate = animate;
        if (!ReferenceEquals(palette, _palette))
        {
            _palette = palette;
            Ring.SetColors(palette.RingColors);
        }

        Ring.ClearPointer();
        _keyboardDriven = false;
        _lastPointer = new Point(double.NaN, double.NaN);
        UpdateCenter();

        ShowActivated = activate;
        WindowInterop.SetBounds(Handle, bounds);
        if (animate)
        {
            Root.Opacity = 0;
            RootScale.ScaleX = RootScale.ScaleY = 0.85;
        }
        else
        {
            StopAnimations();
        }

        Show();
        ReapplyBounds(); // Moving to a monitor with another DPI can resize the window during Show.
        IsShown = activate;
        UpdateFocus();
        if (activate)
        {
            _focusTick.Start();
            Activate();
            Keyboard.Focus(this);
            StartTracking();
        }

        if (animate)
        {
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            Root.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, OpenDuration) { EasingFunction = ease });
            RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.85, 1, OpenDuration) { EasingFunction = ease });
            RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.85, 1, OpenDuration) { EasingFunction = ease });
            Ring.PlayEntrance();
        }
    }

    /// <summary>Hides the ring without destroying the window.</summary>
    public void HideOverlay()
    {
        IsShown = false;
        GestureActive = false;
        StopTracking();
        _focusTick.Stop();
        StopAnimations();
        Ring.ClearPointer();
        Hide();
    }

    /// <summary>Shows the progress of a running job in the center, or hides it.</summary>
    /// <param name="progress">Fraction done and a short text.</param>
    public void SetProgress((double Fraction, string Text)? progress) => Ring.SetProgress(progress);

    private void StartTracking()
    {
        if (!_tracking)
        {
            _tracking = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void StopTracking()
    {
        if (_tracking)
        {
            _tracking = false;
            CompositionTarget.Rendering -= OnRendering;
        }
    }

    /// <summary>Once per rendered frame while open: follow the pointer wherever it is (also outside the window).</summary>
    private void OnRendering(object? sender, EventArgs e)
    {
        if (!IsShown || PresentationSource.FromVisual(Ring) is null)
        {
            return;
        }

        var screen = _cursor();
        var local = Ring.PointFromScreen(new Point(screen.X, screen.Y));

        // The keyboard owns the selection until the mouse really moves.
        var moved = double.IsNaN(_lastPointer.X) || Math.Abs(local.X - _lastPointer.X) + Math.Abs(local.Y - _lastPointer.Y) > 2;
        if (moved && !double.IsNaN(_lastPointer.X))
        {
            _keyboardDriven = false;
        }

        _lastPointer = local;
        if (!_keyboardDriven)
        {
            Ring.Track(local, GestureActive ? double.PositiveInfinity : HaloRing.Reach);
        }
    }

    private static RingSlice ToRingSlice(SliceViewModel slice) => new(
        slice.Index,
        slice.Title,
        slice.Icon,
        slice.Item.Subtitle,
        slice.IsSubmenu ? "Rest here to open"
            : slice.IsPinnable ? $"Shift+{slice.Index} pins"
            : slice.Item.Description ?? $"Press {slice.Index}",
        slice.IsEnabled,
        slice.IsSubmenu);

    private void InvokeSlot(int slot)
    {
        if (slot >= 0 && slot < _viewModel.Slices.Count)
        {
            _viewModel.InvokeCommand.Execute(_viewModel.Slices[slot]);
        }
    }

    private void OnCenterInvoked()
    {
        if (!_viewModel.ClearSearch() && !_viewModel.GoBack())
        {
            DismissRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>Shows the running focus session around the center; hidden when idle or while searching.</summary>
    private void UpdateFocus()
    {
        var focus = _viewModel.Focus.Snapshot;
        if (focus.Phase == FocusPhase.Idle || _viewModel.IsSearching)
        {
            Ring.SetFocus(null);
            UpdateCenter();
            return;
        }

        var color = focus.Phase == FocusPhase.Break ? BreakColor : ((SolidColorBrush)_palette.Accent).Color;
        Ring.SetFocus((focus.RemainingFraction, color, focus.IsPaused));
        UpdateCenter();
    }

    private void UpdateCenter()
    {
        var hint = _viewModel.CenterHint;
        var focus = _viewModel.Focus.Snapshot;
        if (focus.Phase != FocusPhase.Idle && !_viewModel.IsSearching && !_viewModel.CanGoBack)
        {
            // At the top level the hint shows the session's time left.
            var phase = focus.Phase == FocusPhase.Break ? "Break" : "Focus";
            hint = focus.IsPaused ? $"{phase} paused · {focus.RemainingText}" : $"{phase} · {focus.RemainingText} left";
        }

        Ring.SetCenter(_viewModel.CenterTitle, hint);
    }

    private void StopAnimations()
    {
        Root.BeginAnimation(OpacityProperty, null);
        RootScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        RootScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        LevelScale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
        LevelScale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
        Ring.BeginAnimation(OpacityProperty, null);
        Root.Opacity = 1;
        RootScale.ScaleX = RootScale.ScaleY = 1;
    }

    private void ReapplyBounds()
    {
        if (_targetBounds.Width > 0)
        {
            WindowInterop.SetBounds(Handle, _targetBounds);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        // The view model sets LevelTitle before Slices, so rebuilding on Slices sees both.
        if (e.PropertyName is nameof(OverlayViewModel.Slices))
        {
            RebuildRing();
        }

        if (e.PropertyName is nameof(OverlayViewModel.Slices) or nameof(OverlayViewModel.SearchText))
        {
            UpdateFocus();
        }
    }

    private void RebuildRing()
    {
        var slices = _viewModel.Slices;
        if (_builtSlices is not null && _builtSlices.SequenceEqual(slices))
        {
            return;
        }

        var depth = _viewModel.Depth;
        var animate = IsShown && _animate;
        Ring.SetSlices([.. slices.Select(ToRingSlice)], _viewModel.CanGoBack, playEntrance: animate);
        _builtSlices = slices;
        if (animate && depth != _builtDepth)
        {
            // Into a submenu zooms in from slightly small; back out zooms in from slightly large.
            var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            var zoom = new DoubleAnimation(depth > _builtDepth ? 0.86 : 1.12, 1, LevelDuration) { EasingFunction = ease };
            LevelScale.BeginAnimation(ScaleTransform.ScaleXProperty, zoom);
            LevelScale.BeginAnimation(ScaleTransform.ScaleYProperty, zoom);
            Ring.BeginAnimation(OpacityProperty, new DoubleAnimation(0.3, 1, LevelDuration) { EasingFunction = ease });
        }

        _builtDepth = depth;
        UpdateCenter();
    }

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        switch (key)
        {
            case Key.Escape:
                // First Esc leaves search, the next one closes the ring.
                if (!_viewModel.ClearSearch())
                {
                    DismissRequested?.Invoke(this, EventArgs.Empty);
                }

                e.Handled = true;
                break;
            case Key.Back:
                if (!_viewModel.BackspaceSearch())
                {
                    _viewModel.GoBack();
                }

                e.Handled = true;
                break;
            case Key.Right or Key.Down:
                _keyboardDriven = true;
                Ring.Step(+1);
                e.Handled = true;
                break;
            case Key.Left or Key.Up:
                _keyboardDriven = true;
                Ring.Step(-1);
                e.Handled = true;
                break;
            case Key.Enter or Key.Space when Ring.Current is { } slot && (key == Key.Enter || (_keyboardDriven && !_viewModel.IsSearching)):
                InvokeSlot(slot);
                e.Handled = true;
                break;
            case Key.Enter:
                e.Handled = _viewModel.InvokeFirst();
                break;
            case >= Key.D1 and <= Key.D8 when Keyboard.Modifiers == ModifierKeys.Shift:
                e.Handled = _viewModel.TogglePin(key - Key.D1 + 1);
                break;
            case >= Key.D1 and <= Key.D8 when Keyboard.Modifiers == ModifierKeys.None:
                e.Handled = _viewModel.InvokeIndex(key - Key.D1 + 1);
                break;
            case >= Key.NumPad1 and <= Key.NumPad8:
                e.Handled = _viewModel.InvokeIndex(key - Key.NumPad1 + 1);
                break;
        }
    }

    /// <summary>Typing a letter starts type-to-search; while searching, any printable text extends the query.</summary>
    private void OnPreviewTextInput(object sender, TextCompositionEventArgs e)
    {
        var text = e.Text;
        if (string.IsNullOrEmpty(text) || char.IsControl(text[0]))
        {
            return;
        }

        if (_viewModel.IsSearching || char.IsLetter(text[0]))
        {
            _viewModel.AppendSearch(text);
            e.Handled = true;
        }
    }
}
