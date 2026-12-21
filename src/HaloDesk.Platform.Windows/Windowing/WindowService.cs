using HaloDesk.Core.Geometry;
using HaloDesk.Core.Platform;
using HaloDesk.Platform.Windows.Theming;

namespace HaloDesk.Platform.Windows.Windowing;

/// <summary>Implements <see cref="IWindowService"/> on top of <see cref="WindowInterop"/> and <see cref="IFocusService"/>.</summary>
public sealed class WindowService : IWindowService
{
    private readonly IFocusService _focus;

    /// <summary>Initializes a new instance of the <see cref="WindowService"/> class.</summary>
    /// <param name="focus">Focus service.</param>
    public WindowService(IFocusService focus) => _focus = focus;

    /// <inheritdoc />
    public void MakeToolWindow(nint hwnd) => WindowInterop.MakeToolWindow(hwnd);

    /// <inheritdoc />
    public void SetBounds(nint hwnd, Rect bounds, bool topmost)
    {
        if (topmost)
        {
            WindowInterop.SetBounds(hwnd, bounds);
            return;
        }

        WindowInterop.Move(hwnd, bounds);
    }

    /// <inheritdoc />
    public bool BringToForeground(nint hwnd) => _focus.BringToForeground(hwnd);

    /// <inheritdoc />
    public void SetDarkTitleBar(nint hwnd, bool dark) => WindowInterop.SetDarkTitleBar(hwnd, dark);

    /// <inheritdoc />
    public bool AppsUseLightTheme() => SystemTheme.AppsUseLightTheme();
}
