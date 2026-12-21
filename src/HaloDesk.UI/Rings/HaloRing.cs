using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using HaloDesk.Core.Geometry;
using Point = System.Windows.Point;

namespace HaloDesk.UI.Rings;

/// <summary>
/// HaloDesk's own radial menu, drawn rather than templated so every part can move: separate slice segments with gaps, the
/// aimed-at slice filling with the accent and popping outward, an accent dot orbiting the ring toward the pointer, and a
/// center disc that says what the ring acts on (or what the aimed-at slice does). Slot 0 is at 12 o'clock, then clockwise.
/// It decides nothing itself: it raises <see cref="SliceInvoked"/> (a click, or resting on a submenu) and
/// <see cref="CenterInvoked"/>, and the host feeds it the pointer (<see cref="Track"/>) unless <see cref="TrackMouse"/> is set.
/// </summary>
public sealed class HaloRing : FrameworkElement
{
    /// <summary>Element size in DIPs (square): the ring, its pop-out, the orbit and room for the shadow.</summary>
    public const double Size = 404;

    /// <summary>Radius of the slices' inner edge; inside it is the center disc.</summary>
    public const double InnerRadius = 67;

    /// <summary>Radius of the slices' outer edge.</summary>
    public const double OuterRadius = 174;

    /// <summary>How far from the center the ring reacts to the pointer (its edge plus the pop-out).</summary>
    public const double Reach = OuterRadius + 16;

    private const double PopOut = 9;
    private const double PopGrow = 5;
    private const double OrbitRadius = 195;
    private const double GapDips = 3.5;
    private const double CenterRadius = 59;
    private const double ArcRadius = 63;
    private const double EaseRate = 18;
    private const double EntranceSeconds = 0.17;
    private const double EntranceStagger = 0.018;

    private static readonly TimeSpan DwellToExpand = TimeSpan.FromMilliseconds(450);
    private static readonly Point C = new(Size / 2, Size / 2);
    private static readonly Typeface TextFace = new(new FontFamily("Segoe UI Variable Text, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
    private static readonly Typeface TitleFace = new(new FontFamily("Segoe UI Variable Display, Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Typeface IconFace = new(new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    private IReadOnlyList<RingSlice> _slices = [];
    private double[] _pop = [];
    private RingColors _colors = RingColors.Light;
    private Shades _shades = Shades.For(RingColors.Light);
    private int? _current;
    private int? _pressed;
    private bool _pointerDriven;
    private bool _centerHot;
    private bool _orbitShown;
    private double _orbitAngle;
    private double _orbitTarget;
    private double _orbitOpacity;
    private double _entrance = 1;
    private string _title = string.Empty;
    private string _hint = string.Empty;
    private bool _nested;
    private (double Fraction, Color Color, bool Paused)? _focus;
    private (double Fraction, string Text)? _progress;
    private bool _looping;
    private long _lastFrame;
    private long _dwellStart;

    /// <summary>Initializes a new instance of the <see cref="HaloRing"/> class.</summary>
    public HaloRing()
    {
        Width = Height = Size;
        Focusable = false;
        IsVisibleChanged += (_, _) => UpdateLoop();
    }

    /// <summary>Raised when a slice is clicked or a submenu slice is rested on (0-based slot).</summary>
    public event EventHandler<int>? SliceInvoked;

    /// <summary>Raised when the center disc is clicked (back in a nested ring, otherwise close).</summary>
    public event EventHandler? CenterInvoked;

    /// <summary>Gets the aimed-at (or keyboard-selected) slot, if any.</summary>
    public int? Current => _current;

    /// <summary>Gets or sets a value indicating whether changes glide and slices pop in (false: reduce motion).</summary>
    public bool Animate { get; set; } = true;

    /// <summary>Gets or sets a value indicating whether the ring follows mouse moves over itself (for hosts that do not call <see cref="Track"/>).</summary>
    public bool TrackMouse { get; set; }

    /// <summary>Shows a ring level.</summary>
    /// <param name="slices">The slices, slot 0 at 12 o'clock then clockwise.</param>
    /// <param name="nested">Whether this is a nested level (the center shows a back arrow).</param>
    /// <param name="playEntrance">Whether the slices pop in one after another.</param>
    public void SetSlices(IReadOnlyList<RingSlice> slices, bool nested, bool playEntrance)
    {
        ArgumentNullException.ThrowIfNull(slices);
        _slices = slices;
        _pop = new double[slices.Count];
        _nested = nested;
        _current = null;
        _pressed = null;
        _pointerDriven = false;
        _entrance = playEntrance && Animate ? 0 : 1;
        _dwellStart = Stopwatch.GetTimestamp();
        InvalidateVisual();
    }

    /// <summary>Plays the slices' pop-in again (the ring was reopened).</summary>
    public void PlayEntrance()
    {
        _entrance = Animate ? 0 : 1;
        InvalidateVisual();
    }

    /// <summary>Sets the colors.</summary>
    /// <param name="colors">Theme colors.</param>
    public void SetColors(RingColors colors)
    {
        _colors = colors ?? throw new ArgumentNullException(nameof(colors));
        _shades = Shades.For(colors);
        InvalidateVisual();
    }

    /// <summary>Sets the center's text for when no slice is aimed at.</summary>
    /// <param name="title">Main line.</param>
    /// <param name="hint">Small line under it.</param>
    public void SetCenter(string title, string hint)
    {
        _title = title;
        _hint = hint;
        InvalidateVisual();
    }

    /// <summary>Sets the Focus Dial arc around the center, or hides it.</summary>
    /// <param name="focus">Remaining fraction, color and paused state; <see langword="null"/> hides it.</param>
    public void SetFocus((double Fraction, Color Color, bool Paused)? focus)
    {
        _focus = focus;
        InvalidateVisual();
    }

    /// <summary>Sets the progress of a running job (an arc around the center and a line of text), or hides it.</summary>
    /// <param name="progress">Fraction done and text; <see langword="null"/> hides it.</param>
    public void SetProgress((double Fraction, string Text)? progress)
    {
        _progress = progress;
        InvalidateVisual();
    }

    /// <summary>Clears the aimed-at slice, the press and the orbit dot.</summary>
    public void ClearPointer()
    {
        _orbitShown = false;
        _centerHot = false;
        _pressed = null;
        SetCurrent(null, byPointer: false);
    }

    /// <summary>Follows the pointer (DIPs relative to this element).</summary>
    /// <param name="position">Pointer position.</param>
    /// <param name="reach">Beyond this distance from the center nothing is aimed at (∞ during a gesture).</param>
    public void Track(Point position, double reach)
    {
        var dx = position.X - C.X;
        var dy = position.Y - C.Y;
        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        var aiming = distance >= InnerRadius - 4;
        _centerHot = distance < CenterRadius;
        if (aiming)
        {
            _orbitTarget = Math.Atan2(dx, -dy) * 180 / Math.PI;
            if (!_orbitShown)
            {
                _orbitAngle = _orbitTarget; // Appear where the pointer is, then follow it.
            }
        }

        _orbitShown = aiming;
        SetCurrent(aiming && distance <= reach ? RadialHitTest.SliceAt(dx, dy, _slices.Count, InnerRadius - 4) : null, byPointer: true);
    }

    /// <summary>Moves the keyboard selection by <paramref name="step"/> slots (clockwise positive).</summary>
    /// <param name="step">+1 or -1.</param>
    public void Step(int step)
    {
        if (_slices.Count == 0)
        {
            return;
        }

        var from = _current ?? (step > 0 ? -1 : 0);
        var slot = (((from + step) % _slices.Count) + _slices.Count) % _slices.Count;
        SetCurrent(slot, byPointer: false);

        // The orbit dot points at the selected slice too.
        _orbitTarget = slot * 360.0 / _slices.Count;
        if (!_orbitShown)
        {
            _orbitAngle = _orbitTarget;
        }

        _orbitShown = true;
    }

    /// <inheritdoc />
    protected override void OnRender(DrawingContext drawingContext)
    {
        ArgumentNullException.ThrowIfNull(drawingContext);
        var dc = drawingContext;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        // A faint orbit with the accent dot that follows the pointer.
        dc.PushOpacity(0.55);
        dc.DrawEllipse(null, new Pen(Brush(_colors.Border), 1), C, OrbitRadius, OrbitRadius);
        dc.Pop();
        if (_orbitOpacity > 0.01)
        {
            dc.PushOpacity(_orbitOpacity);
            dc.DrawEllipse(Brush(_colors.Accent), null, Polar(OrbitRadius, _orbitAngle), 4, 4);
            dc.Pop();
        }

        // The groove the slices sit in: shaded the other way round (dark at the top), so the slices look raised.
        var count = _slices.Count;
        if (count > 0)
        {
            var groove = new EllipseGeometry(C, OuterRadius + 3, OuterRadius + 3);
            var hole = new EllipseGeometry(C, InnerRadius - 3, InnerRadius - 3);
            dc.PushOpacity(Math.Clamp(_entrance / EntranceSeconds, 0, 1));
            dc.DrawGeometry(Vertical(_shades.GrooveTop, _shades.GrooveBottom), null, new CombinedGeometry(GeometryCombineMode.Exclude, groove, hole));
            dc.Pop();
        }

        for (var i = 0; i < count; i++)
        {
            DrawSlice(dc, i, 360.0 / count, dpi);
        }

        DrawCenter(dc, dpi);
    }

    /// <inheritdoc />
    protected override void OnMouseMove(MouseEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseMove(e);
        if (TrackMouse)
        {
            Track(e.GetPosition(this), Reach);
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (TrackMouse && !IsMouseCaptured)
        {
            ClearPointer();
        }
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonDown(e);
        if (TrackMouse)
        {
            Track(e.GetPosition(this), Reach);
        }

        _pressed = _centerHot ? -1 : _current;
        CaptureMouse();
        InvalidateVisual();
        e.Handled = true;
    }

    /// <inheritdoc />
    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        base.OnMouseLeftButtonUp(e);
        ReleaseMouseCapture();
        var pressed = _pressed;
        _pressed = null;
        InvalidateVisual();
        e.Handled = true;
        if (pressed == -1 && _centerHot)
        {
            CenterInvoked?.Invoke(this, EventArgs.Empty);
        }
        else if (pressed is { } slot && slot >= 0 && slot == _current && _slices[slot].IsEnabled)
        {
            SliceInvoked?.Invoke(this, slot);
        }
    }

    /// <inheritdoc />
    protected override HitTestResult? HitTestCore(PointHitTestParameters hitTestParameters)
    {
        // Only the ring takes the mouse; the corners stay click-through.
        ArgumentNullException.ThrowIfNull(hitTestParameters);
        var p = hitTestParameters.HitPoint;
        var distance = Math.Sqrt(((p.X - C.X) * (p.X - C.X)) + ((p.Y - C.Y) * (p.Y - C.Y)));
        return distance <= Reach ? new PointHitTestResult(this, p) : null;
    }

    private static SolidColorBrush Brush(Color color) => new(color);

    private static Color Mix(Color a, Color b, double t) => Color.FromArgb(
        (byte)(a.A + ((b.A - a.A) * t)),
        (byte)(a.R + ((b.R - a.R) * t)),
        (byte)(a.G + ((b.G - a.G) * t)),
        (byte)(a.B + ((b.B - a.B) * t)));

    private static Color WithAlpha(Color c, byte alpha) => Color.FromArgb(alpha, c.R, c.G, c.B);

    /// <summary>A top-to-bottom gradient across the whole ring, so every slice is lit by the same light from above.</summary>
    private static LinearGradientBrush Vertical(Color top, Color bottom) => new(top, bottom, new Point(C.X, C.Y - OuterRadius), new Point(C.X, C.Y + OuterRadius))
    {
        MappingMode = BrushMappingMode.Absolute,
    };

    /// <summary>White on dark accents, near-black on light ones (the dark theme's light blue), for readable labels.</summary>
    private static Color OnAccent(Color accent) =>
        ((0.2126 * accent.R) + (0.7152 * accent.G) + (0.0722 * accent.B)) / 255 > 0.6 ? Color.FromRgb(0x10, 0x10, 0x10) : Colors.White;

    private static Point Polar(double radius, double degrees, Point? center = null)
    {
        var c = center ?? C;
        var radians = degrees * Math.PI / 180;
        return new Point(c.X + (radius * Math.Sin(radians)), c.Y - (radius * Math.Cos(radians)));
    }

    /// <summary>A ring segment from <paramref name="from"/> to <paramref name="to"/> degrees (clockwise from 12 o'clock).</summary>
    private static StreamGeometry Segment(Point center, double inner, double outer, double from, double to)
    {
        var geometry = new StreamGeometry();
        using (var ctx = geometry.Open())
        {
            var large = to - from > 180;
            ctx.BeginFigure(Polar(inner, from, center), isFilled: true, isClosed: true);
            ctx.LineTo(Polar(outer, from, center), isStroked: true, isSmoothJoin: true);
            ctx.ArcTo(Polar(outer, to, center), new Size(outer, outer), 0, large, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
            ctx.LineTo(Polar(inner, to, center), isStroked: true, isSmoothJoin: true);
            ctx.ArcTo(Polar(inner, from, center), new Size(inner, inner), 0, large, SweepDirection.Counterclockwise, isStroked: true, isSmoothJoin: true);
        }

        geometry.Freeze();
        return geometry;
    }

    private static FormattedText Text(string text, Typeface face, double size, Brush brush, double dpi, double maxWidth = 0, int maxLines = 1)
    {
        var formatted = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, dpi)
        {
            TextAlignment = maxWidth > 0 ? TextAlignment.Center : TextAlignment.Left,
            Trimming = TextTrimming.CharacterEllipsis,
            MaxLineCount = maxLines,
        };
        if (maxWidth > 0)
        {
            formatted.MaxTextWidth = maxWidth;
        }

        return formatted;
    }

    /// <summary>Draws text horizontally centered on <paramref name="x"/> (wrapped text is centered within its box).</summary>
    private static void DrawCentered(DrawingContext dc, FormattedText text, double x, double y)
    {
        var box = text.MaxTextWidth > 0 ? text.MaxTextWidth : text.Width;
        dc.DrawText(text, new Point(x - (box / 2), y));
    }

    private void SetCurrent(int? slot, bool byPointer)
    {
        _pointerDriven = byPointer;
        if (slot == _current)
        {
            return;
        }

        _current = slot;
        _dwellStart = Stopwatch.GetTimestamp();
        InvalidateVisual();
    }

    /// <summary>Runs the animations once per rendered frame while the ring is visible, and nothing while it is hidden.</summary>
    private void UpdateLoop()
    {
        if (IsVisible && !_looping)
        {
            _looping = true;
            _lastFrame = Stopwatch.GetTimestamp();
            CompositionTarget.Rendering += OnFrame;
        }
        else if (!IsVisible && _looping)
        {
            _looping = false;
            CompositionTarget.Rendering -= OnFrame;
        }
    }

    private void OnFrame(object? sender, EventArgs e)
    {
        var now = Stopwatch.GetTimestamp();
        var seconds = Math.Min(Stopwatch.GetElapsedTime(_lastFrame, now).TotalSeconds, 0.1);
        _lastFrame = now;

        // Resting on a submenu with the pointer opens it.
        if (_pointerDriven && _current is { } slot && slot < _slices.Count && _slices[slot] is { IsSubmenu: true, IsEnabled: true }
            && _pressed is null && Stopwatch.GetElapsedTime(_dwellStart) >= DwellToExpand)
        {
            _dwellStart = long.MaxValue / 2; // Once per rest.
            SliceInvoked?.Invoke(this, slot);
            return;
        }

        var changed = false;
        var k = Animate ? 1 - Math.Exp(-EaseRate * seconds) : 1;
        for (var i = 0; i < _pop.Length; i++)
        {
            var target = i == _current ? 1.0 : 0.0;
            if (_pop[i] != target)
            {
                _pop[i] = Math.Abs(_pop[i] - target) < 0.003 ? target : _pop[i] + ((target - _pop[i]) * k);
                changed = true;
            }
        }

        if (_orbitShown)
        {
            var delta = ((((_orbitTarget - _orbitAngle) % 360) + 540) % 360) - 180; // The short way round.
            if (Math.Abs(delta) > 0.05)
            {
                _orbitAngle += delta * k;
                changed = true;
            }
        }

        var orbit = _orbitShown ? 1.0 : 0.0;
        if (_orbitOpacity != orbit)
        {
            _orbitOpacity = Math.Abs(_orbitOpacity - orbit) < 0.01 ? orbit : _orbitOpacity + ((orbit - _orbitOpacity) * k);
            changed = true;
        }

        if (_entrance < 1)
        {
            _entrance = Animate ? Math.Min(1, _entrance + seconds) : 1;
            changed = true;
        }

        if (changed)
        {
            InvalidateVisual();
        }
    }

    private void DrawSlice(DrawingContext dc, int i, double span, double dpi)
    {
        var slice = _slices[i];
        var pop = _pop[i];

        // Pop-in: each slice grows and fades in a little after the one before it.
        var local = Math.Clamp((_entrance - (i * EntranceStagger)) / EntranceSeconds, 0, 1);
        var grow = 1 - Math.Pow(1 - local, 3);
        if (grow <= 0)
        {
            return;
        }

        var mid = i * span;
        var gap = GapDips / ((InnerRadius + OuterRadius) / 2) * 180 / Math.PI;
        var full = span >= 359.9;
        var from = full ? 0 : mid - (span / 2) + (gap / 2);
        var to = full ? 359.99 : mid + (span / 2) - (gap / 2);
        var center = Polar(PopOut * pop, mid);
        var scale = (0.7 + (0.3 * grow)) * (_pressed == i ? 0.97 : 1);

        dc.PushOpacity(grow * (slice.IsEnabled ? 1 : 0.4));
        dc.PushTransform(new ScaleTransform(scale, scale, C.X, C.Y));

        var onAccent = OnAccent(_colors.Accent);
        // Raised: lighter at the top, darker at the bottom, with a bevel edge (highlight above, shade below). The aimed-at
        // slice turns into the same shading in the accent.
        var s = _shades;
        var fill = Vertical(Mix(s.Top, s.AccentTop, pop), Mix(s.Bottom, s.AccentBottom, pop));
        var stroke = new Pen(Vertical(Mix(s.Highlight, s.AccentHighlight, pop), Mix(s.Shadow, s.AccentBottom, pop)), 1);
        dc.DrawGeometry(fill, stroke, Segment(center, InnerRadius, OuterRadius + (PopGrow * pop), from, to));

        // The editor's active tool: an accent bar along the slice's inner edge.
        if (slice.IsActive && pop < 1)
        {
            var bar = new Pen(Brush(_colors.Accent), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var arc = new StreamGeometry();
            using (var ctx = arc.Open())
            {
                ctx.BeginFigure(Polar(InnerRadius + 4, mid - (span / 4), center), isFilled: false, isClosed: false);
                ctx.ArcTo(Polar(InnerRadius + 4, mid + (span / 4), center), new Size(InnerRadius + 4, InnerRadius + 4), 0, false, SweepDirection.Clockwise, true, false);
            }

            arc.Freeze();
            dc.PushOpacity(1 - pop);
            dc.DrawGeometry(null, bar, arc);
            dc.Pop();
        }

        // Icon, title and subtitle, centered in the slice; white once the slice is filled.
        var textColor = slice.IsActive ? Mix(_colors.Accent, onAccent, pop) : Mix(_colors.Text, onAccent, pop);
        var text = Brush(textColor);
        var muted = Brush(Mix(WithAlpha(_colors.Text, 0x99), WithAlpha(onAccent, 0xDD), pop));
        var at = Polar(((InnerRadius + OuterRadius) / 2) + (PopOut * pop * 0.6), mid);
        var title = slice.IsSubmenu ? slice.Title + " ›" : slice.Title;
        var icon = Text(slice.Icon, IconFace, 24, text, dpi);
        var titleText = Text(title, TitleFace, 12, text, dpi, maxWidth: 90, maxLines: slice.Subtitle is null ? 2 : 1);
        var sub = slice.Subtitle is null ? null : Text(slice.Subtitle, TextFace, 10.5, muted, dpi, maxWidth: 90);
        var height = icon.Height + 1 + titleText.Height + (sub?.Height ?? 0);
        var y = at.Y - (height / 2);
        DrawCentered(dc, icon, at.X, y);
        y += icon.Height + 1;
        DrawCentered(dc, titleText, at.X, y);
        if (sub is not null)
        {
            DrawCentered(dc, sub, at.X, y + titleText.Height);
        }

        dc.Pop();
        dc.Pop();
    }

    private void DrawCenter(DrawingContext dc, double dpi)
    {
        // A dome lit from the upper left, with a bevel rim like the slices'.
        var hot = _centerHot && _orbitOpacity < 0.5;
        var s = _shades;
        var tint = hot ? 0.14 : 0;
        var dome = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.38, 0.28),
            Center = new Point(0.45, 0.4),
            RadiusX = 0.7,
            RadiusY = 0.7,
            GradientStops =
            {
                new GradientStop(Mix(s.Highlight, s.AccentTop, tint), 0),
                new GradientStop(Mix(s.Top, s.AccentTop, tint), 0.45),
                new GradientStop(Mix(s.Bottom, s.AccentBottom, tint), 1),
            },
        };
        var rim = new Pen(new LinearGradientBrush(s.Highlight, s.Shadow, 90), 1.5);
        dc.DrawEllipse(dome, rim, C, CenterRadius, CenterRadius);

        // Progress of a running job, else the Focus Dial.
        if (_progress is { } progress)
        {
            DrawArc(dc, progress.Fraction, _colors.Accent, 1);
        }
        else if (_focus is { } focus)
        {
            dc.DrawEllipse(null, new Pen(Brush(_colors.Border), 3), C, ArcRadius, ArcRadius);
            DrawArc(dc, focus.Fraction, focus.Color, focus.Paused ? 0.5 : 1);
        }

        // What the aimed-at slice does, otherwise what the ring acts on.
        string title, hint;
        if (_current is { } slot && slot < _slices.Count)
        {
            var slice = _slices[slot];
            title = slice.Title;
            hint = !slice.IsEnabled ? "Not available here" : slice.Hint ?? string.Empty;
        }
        else
        {
            title = _title;
            hint = _progress?.Text ?? _hint;
        }

        var text = Brush(_colors.Text);
        var muted = Brush(WithAlpha(_colors.Text, 0xA0));
        var titleText = Text(title, TitleFace, 13.5, text, dpi, maxWidth: 108, maxLines: 2);
        var hintText = Text(hint, TextFace, 10, muted, dpi, maxWidth: 104, maxLines: 2);
        var back = _nested && _current is null ? Text("", IconFace, 12, text, dpi) : null;
        var height = (back?.Height ?? 0) + titleText.Height + 2 + hintText.Height;
        var y = C.Y - (height / 2);
        if (back is not null)
        {
            DrawCentered(dc, back, C.X, y);
            y += back.Height;
        }

        DrawCentered(dc, titleText, C.X, y);
        DrawCentered(dc, hintText, C.X, y + titleText.Height + 2);
    }

    private static void DrawArc(DrawingContext dc, double fraction, Color color, double opacity)
    {
        var pen = new Pen(Brush(color), 3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        dc.PushOpacity(opacity);
        if (fraction >= 0.999)
        {
            dc.DrawEllipse(null, pen, C, ArcRadius, ArcRadius);
        }
        else if (fraction > 0)
        {
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(Polar(ArcRadius, 0), isFilled: false, isClosed: false);
                ctx.ArcTo(Polar(ArcRadius, fraction * 360), new Size(ArcRadius, ArcRadius), 0, fraction > 0.5, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: false);
            }

            geometry.Freeze();
            dc.DrawGeometry(null, pen, geometry);
        }

        dc.Pop();
    }

    /// <summary>
    /// The light and dark shades behind the raised look, derived from the theme: in the light theme near-white highlights
    /// over soft grays, in the dark theme charcoal over near-black, so both read as lit from above.
    /// </summary>
    private sealed record Shades(
        Color Top,
        Color Bottom,
        Color Highlight,
        Color Shadow,
        Color GrooveTop,
        Color GrooveBottom,
        Color AccentTop,
        Color AccentBottom,
        Color AccentHighlight)
    {
        public static Shades For(RingColors colors)
        {
            var surface = colors.Surface;
            var dark = ((0.2126 * surface.R) + (0.7152 * surface.G) + (0.0722 * surface.B)) / 255 < 0.5;
            var white = Colors.White;
            var black = Colors.Black;
            var slate = Color.FromRgb(0x4A, 0x5A, 0x70);
            var accent = colors.Accent;
            return dark
                ? new Shades(
                    Top: Mix(surface, white, 0.10),
                    Bottom: Mix(surface, black, 0.32),
                    Highlight: Mix(surface, white, 0.24),
                    Shadow: Mix(surface, black, 0.55),
                    GrooveTop: Mix(surface, black, 0.62),
                    GrooveBottom: Mix(surface, black, 0.30),
                    AccentTop: Mix(accent, white, 0.12),
                    AccentBottom: Mix(accent, black, 0.28),
                    AccentHighlight: Mix(accent, white, 0.40))
                : new Shades(
                    // Light: white lit faces shading into a cool slate gray, so the depth reads on a light desktop too.
                    Top: white,
                    Bottom: Mix(surface, slate, 0.26),
                    Highlight: white,
                    Shadow: Mix(surface, slate, 0.48),
                    GrooveTop: Mix(surface, slate, 0.46),
                    GrooveBottom: Mix(surface, slate, 0.16),
                    AccentTop: Mix(accent, white, 0.18),
                    AccentBottom: Mix(accent, black, 0.22),
                    AccentHighlight: Mix(accent, white, 0.45));
        }
    }
}
