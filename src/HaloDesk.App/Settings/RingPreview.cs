using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using HaloDesk.App.Theming;
using HaloDesk.Core.Geometry;
using Point = System.Windows.Point;
using HaloDesk.Core.Rings;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.App.Settings;

/// <summary>
/// Live preview of one ring level as the overlay will show it: slot 1 at 12 o'clock, clockwise, a provider spanning its slots.
/// Click selects a slice, dragging a slice onto another moves it, and actions dragged from the palette can be dropped on a
/// slice (replace) or in the middle (add). Drag-and-drop is a view concern; the window forwards the drops to the view model.
/// </summary>
internal sealed class RingPreview : FrameworkElement
{
    /// <summary>Data format for a slice being moved within the preview.</summary>
    public const string SliceFormat = "HaloDesk.SliceIndex";

    /// <summary>Data format for an action dragged from the palette.</summary>
    public const string ActionFormat = "HaloDesk.ActionId";

    public static readonly DependencyProperty SlicesProperty = DependencyProperty.Register(
        nameof(Slices), typeof(ObservableCollection<SliceDraft>), typeof(RingPreview), new FrameworkPropertyMetadata(null, OnSlicesChanged));

    public static readonly DependencyProperty SelectedSliceProperty = DependencyProperty.Register(
        nameof(SelectedSlice), typeof(SliceDraft), typeof(RingPreview), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private static readonly Typeface TitleFace = new("Segoe UI");
    private static readonly Typeface IconFace = new(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private PreviewBrushes _brushes = PreviewBrushes.For(ThemePalette.Light);

    /// <summary>Sets the theme the preview is drawn in: the same colors as the real ring.</summary>
    public ThemePalette Palette
    {
        set
        {
            _brushes = PreviewBrushes.For(value);
            InvalidateVisual();
        }
    }

    private int _hover = -1;
    private Point? _dragStart;
    private int _dragIndex = -1;

    public RingPreview()
    {
        AllowDrop = true;
        Focusable = true;
        FocusVisualStyle = null;
    }

    /// <summary>Raised when a slice is dropped on another position (from, to).</summary>
    public event EventHandler<(int From, int To)>? SliceMoved;

    /// <summary>Raised when an action is dropped (action id, slice index or <see langword="null"/> for the center).</summary>
    public event EventHandler<(string ActionId, int? Index)>? ActionDropped;

    /// <summary>Gets or sets the slices of the level shown.</summary>
    public ObservableCollection<SliceDraft>? Slices
    {
        get => (ObservableCollection<SliceDraft>?)GetValue(SlicesProperty);
        set => SetValue(SlicesProperty, value);
    }

    /// <summary>Gets or sets the selected slice.</summary>
    public SliceDraft? SelectedSlice
    {
        get => (SliceDraft?)GetValue(SelectedSliceProperty);
        set => SetValue(SelectedSliceProperty, value);
    }

    private Point Center => new(ActualWidth / 2, ActualHeight / 2);

    private double Outer => Math.Max(10, (Math.Min(ActualWidth, ActualHeight) / 2) - 4);

    private double Inner => Outer * 0.3;

    /// <summary>Gets the slice under a point, or <see langword="null"/> in the center or outside the ring.</summary>
    /// <param name="point">Point in this control.</param>
    /// <returns>Slice index.</returns>
    public int? SliceAt(Point point)
    {
        var slices = Slices;
        if (slices is null || slices.Count == 0)
        {
            return null;
        }

        var dx = point.X - Center.X;
        var dy = point.Y - Center.Y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        if (distance > Outer + 24)
        {
            return null;
        }

        var totalSlots = Math.Max(1, RingDraft.SlotCount(slices));
        if (RadialHitTest.SliceAt(dx, dy, totalSlots, Inner) is not { } slot)
        {
            return null;
        }

        var cumulative = 0;
        for (var i = 0; i < slices.Count; i++)
        {
            cumulative += slices[i].Slots;
            if (slot < cumulative)
            {
                return i;
            }
        }

        return slices.Count - 1;
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext dc)
    {
        ArgumentNullException.ThrowIfNull(dc);
        var slices = Slices;
        var center = Center;
        dc.DrawEllipse(_brushes.Surface, new Pen(_brushes.Line, 1), center, Outer, Outer);
        if (slices is null || slices.Count == 0)
        {
            DrawCenteredText(dc, "Drag an action here", center, 13, _brushes.Muted, TitleFace);
            return;
        }

        var totalSlots = Math.Max(RingDraft.SlotCount(slices), 1);
        var span = 360.0 / totalSlots;
        var slot = 0;
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        for (var i = 0; i < slices.Count; i++)
        {
            var slice = slices[i];
            var slots = slice.Slots;
            var start = (slot - 0.5) * span;
            var end = (slot + slots - 0.5) * span;
            var fill = ReferenceEquals(slice, SelectedSlice) ? _brushes.Selected : i == _hover ? _brushes.Hover : _brushes.Surface;
            dc.DrawGeometry(fill, new Pen(_brushes.Line, 1), Wedge(center, Inner, Outer, start, end));

            var mid = (start + end) / 2;
            var labelRadius = (Inner + Outer) / 2;
            var at = Polar(center, labelRadius, mid);
            var known = SliceLabels.IsKnown(slice);
            var icon = SliceLabels.Icon(slice.Icon, slice.ActionId, slice.Kind);
            var title = SliceLabels.Title(slice.Title, slice.ActionId, slice.Kind, slice.Provider);
            if (slice.Kind == SliceKind.Provider)
            {
                title += string.Create(CultureInfo.InvariantCulture, $" ×{slots}");
            }
            else if (slice.Kind == SliceKind.Submenu)
            {
                title += " ›";
            }

            var brush = known ? _brushes.Text : _brushes.Unknown;
            DrawCenteredText(dc, icon, at with { Y = at.Y - 9 }, 18, brush, IconFace, pixelsPerDip);
            DrawCenteredText(dc, title, at with { Y = at.Y + 11 }, 11, brush, TitleFace, pixelsPerDip, maxWidth: Math.Max(40, (Outer - Inner) * 0.95));
            DrawCenteredText(dc, (slot + 1).ToString(CultureInfo.InvariantCulture), Polar(center, Outer - 10, mid), 9, _brushes.Muted, TitleFace, pixelsPerDip);
            slot += slots;
        }

        var free = RingDefinition.MaxItems - totalSlots;
        dc.DrawEllipse(_brushes.SurfaceAlt, new Pen(_brushes.Line, 1), center, Inner - 4, Inner - 4);
        DrawCenteredText(
            dc,
            free > 0 ? string.Create(CultureInfo.InvariantCulture, $"+ drop to add\n{free} free") : "full",
            center,
            10,
            free > 0 ? _brushes.Accent : _brushes.Muted,
            TitleFace,
            pixelsPerDip);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        Focus();
        var index = SliceAt(e.GetPosition(this));
        if (index is { } i && Slices is { } slices)
        {
            SelectedSlice = slices[i];
            _dragStart = e.GetPosition(this);
            _dragIndex = i;
        }

        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (e.LeftButton != MouseButtonState.Pressed || _dragStart is not { } start || _dragIndex < 0)
        {
            return;
        }

        var p = e.GetPosition(this);
        if (Math.Abs(p.X - start.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(p.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance)
        {
            return;
        }

        var from = _dragIndex;
        _dragStart = null;
        _dragIndex = -1;
        DragDrop.DoDragDrop(this, new DataObject(SliceFormat, from), DragDropEffects.Move);
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        _dragStart = null;
        _dragIndex = -1;
    }

    /// <inheritdoc />
    protected override void OnDragOver(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnDragOver(e);
        var accepted = e.Data.GetDataPresent(ActionFormat) || e.Data.GetDataPresent(SliceFormat);
        e.Effects = !accepted ? DragDropEffects.None : e.Data.GetDataPresent(SliceFormat) ? DragDropEffects.Move : DragDropEffects.Copy;
        SetHover(accepted ? SliceAt(e.GetPosition(this)) ?? -1 : -1);
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        SetHover(-1);
    }

    /// <inheritdoc />
    protected override void OnDrop(DragEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnDrop(e);
        var target = SliceAt(e.GetPosition(this));
        SetHover(-1);
        if (e.Data.GetData(ActionFormat) is string actionId)
        {
            ActionDropped?.Invoke(this, (actionId, target));
        }
        else if (e.Data.GetData(SliceFormat) is int from && target is { } to)
        {
            SliceMoved?.Invoke(this, (from, to));
        }

        e.Handled = true;
    }

    private static void OnSlicesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var preview = (RingPreview)d;
        if (e.OldValue is ObservableCollection<SliceDraft> old)
        {
            old.CollectionChanged -= preview.OnCollectionChanged;
            foreach (var slice in old)
            {
                slice.Changed -= preview.OnSliceChanged;
            }
        }

        if (e.NewValue is ObservableCollection<SliceDraft> slices)
        {
            slices.CollectionChanged += preview.OnCollectionChanged;
            foreach (var slice in slices)
            {
                slice.Changed += preview.OnSliceChanged;
            }
        }

        preview.InvalidateVisual();
    }

    private static Point Polar(Point center, double radius, double degrees)
    {
        var radians = degrees * Math.PI / 180;
        return new Point(center.X + (radius * Math.Sin(radians)), center.Y - (radius * Math.Cos(radians)));
    }

    private static Geometry Wedge(Point center, double inner, double outer, double startDegrees, double endDegrees)
    {
        if (endDegrees - startDegrees >= 359.9)
        {
            return new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(center, outer, outer), new EllipseGeometry(center, inner, inner));
        }

        var large = endDegrees - startDegrees > 180;
        var figure = new PathFigure { StartPoint = Polar(center, inner, startDegrees), IsClosed = true };
        figure.Segments.Add(new LineSegment(Polar(center, outer, startDegrees), true));
        figure.Segments.Add(new ArcSegment(Polar(center, outer, endDegrees), new Size(outer, outer), 0, large, SweepDirection.Clockwise, true));
        figure.Segments.Add(new LineSegment(Polar(center, inner, endDegrees), true));
        figure.Segments.Add(new ArcSegment(Polar(center, inner, startDegrees), new Size(inner, inner), 0, large, SweepDirection.Counterclockwise, true));
        return new PathGeometry([figure]);
    }

    private static void DrawCenteredText(DrawingContext dc, string text, Point at, double size, Brush brush, Typeface face, double pixelsPerDip = 1, double maxWidth = 0)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, pixelsPerDip)
        {
            TextAlignment = TextAlignment.Center,
            Trimming = TextTrimming.CharacterEllipsis,
            MaxLineCount = 2,
        };

        if (maxWidth > 0)
        {
            formatted.MaxTextWidth = maxWidth;
        }

        dc.DrawText(formatted, new Point(at.X - (maxWidth > 0 ? maxWidth / 2 : 0), at.Y - (formatted.Height / 2)));
    }

    private static SolidColorBrush Frozen(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private void SetHover(int index)
    {
        if (_hover != index)
        {
            _hover = index;
            InvalidateVisual();
        }
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        foreach (var slice in e.OldItems?.OfType<SliceDraft>() ?? [])
        {
            slice.Changed -= OnSliceChanged;
        }

        foreach (var slice in e.NewItems?.OfType<SliceDraft>() ?? [])
        {
            slice.Changed += OnSliceChanged;
        }

        InvalidateVisual();
    }

    private void OnSliceChanged(object? sender, EventArgs e) => InvalidateVisual();

    /// <summary>The preview's brushes, derived from the ring's theme so the editor looks like the overlay.</summary>
    private sealed record PreviewBrushes(Brush Surface, Brush SurfaceAlt, Brush Line, Brush Text, Brush Muted, Brush Accent, Brush Selected, Brush Hover, Brush Unknown)
    {
        public static PreviewBrushes For(ThemePalette palette)
        {
            var accent = ((SolidColorBrush)palette.Accent).Color;
            var text = ((SolidColorBrush)palette.Text).Color;
            return new PreviewBrushes(
                palette.Surface,
                palette.SurfaceAlt,
                palette.Border,
                palette.Text,
                Tint(text, 0x99),
                palette.Accent,
                Tint(accent, palette.IsLight ? (byte)0x40 : (byte)0x59),
                Tint(accent, palette.IsLight ? (byte)0x1F : (byte)0x2E),
                Frozen(palette.IsLight ? "#C42B1C" : "#FF99A4"));
        }

        private static SolidColorBrush Tint(Color color, byte alpha)
        {
            var brush = new SolidColorBrush(Color.FromArgb(alpha, color.R, color.G, color.B));
            brush.Freeze();
            return brush;
        }
    }
}
