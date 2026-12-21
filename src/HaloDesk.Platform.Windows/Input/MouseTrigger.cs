using System.Runtime.InteropServices;
using HaloDesk.Core.Platform;
using Microsoft.Extensions.Logging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace HaloDesk.Platform.Windows.Input;

/// <summary>
/// Middle-button trigger with a <c>WH_MOUSE_LL</c> hook (AGENTS.md §6). The middle press is held back for
/// <see cref="HoldTime"/>: released earlier, the click is replayed to the app; moved more than a few pixels (autoscroll, drag),
/// the press is replayed and passes through; held still, the ring opens. The hook callback only updates a small state machine
/// and posts to the UI thread, always ends with <c>CallNextHookEx</c> for events it does not take, and is removed on exit.
/// </summary>
public sealed partial class MouseTrigger : IMouseTrigger, IDisposable
{
    /// <summary>How long the middle button must be held to open the ring.</summary>
    public static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(250);

    private const int MoveTolerance = 6; // at 100 % scale; a hand never holds a mouse perfectly still

    private readonly HOOKPROC _proc;
    private readonly ILogger<MouseTrigger> _logger;
    private readonly Lock _gate = new();
    private SynchronizationContext? _ui;
    private UnhookWindowsHookExSafeHandle? _hook;
    private Timer? _holdTimer;
    private State _state;
    private System.Drawing.Point _downAt;
    private int _tolerance = MoveTolerance;
    private bool _rightTaken;

    /// <summary>Initializes a new instance of the <see cref="MouseTrigger"/> class.</summary>
    /// <param name="logger">Logger.</param>
    public MouseTrigger(ILogger<MouseTrigger> logger)
    {
        _logger = logger;
        _proc = HookProc; // Rooted for as long as the hook may call it.
    }

    /// <inheritdoc />
    public event EventHandler<PointerClickEventArgs>? Pressed;

    /// <inheritdoc />
    public event EventHandler? Released;

    /// <inheritdoc />
    public event EventHandler<PointerClickEventArgs>? AltRightClicked;

    /// <inheritdoc />
    public bool MiddleButton { get; set; }

    /// <inheritdoc />
    public AltRightClickMode AltRightClick { get; set; }

    private enum State
    {
        Idle,
        Pending,
        Triggered,

        /// <summary>The press was handed back to the app; its release has to follow the same way.</summary>
        PassedOn,
    }

    /// <inheritdoc />
    public bool IsRunning => _hook is { IsInvalid: false };

    /// <inheritdoc />
    public bool Install()
    {
        if (IsRunning)
        {
            return true;
        }

        _ui = SynchronizationContext.Current ?? throw new InvalidOperationException("Install the mouse trigger on the UI thread.");
        _hook = PInvoke.SetWindowsHookEx(WINDOWS_HOOK_ID.WH_MOUSE_LL, _proc, PInvoke.GetModuleHandle((string?)null), 0);
        if (_hook.IsInvalid)
        {
            LogHookFailed(_logger, Marshal.GetLastPInvokeError());
            _hook.Dispose();
            _hook = null;
            return false;
        }

        LogInstalled(_logger);
        return true;
    }

    /// <inheritdoc />
    public void Uninstall()
    {
        lock (_gate)
        {
            _holdTimer?.Dispose();
            _holdTimer = null;
            _state = State.Idle;
        }

        _hook?.Dispose(); // UnhookWindowsHookEx
        _hook = null;
    }

    /// <inheritdoc />
    public void Dispose() => Uninstall();

    private static void Replay(params ReadOnlySpan<MOUSE_EVENT_FLAGS> events)
    {
        Span<INPUT> inputs = stackalloc INPUT[events.Length];
        for (var i = 0; i < events.Length; i++)
        {
            inputs[i] = MouseInput(events[i]);
        }

        _ = PInvoke.SendInput(inputs, Marshal.SizeOf<INPUT>());
    }

    private static INPUT MouseInput(MOUSE_EVENT_FLAGS flags) => new()
    {
        type = INPUT_TYPE.INPUT_MOUSE,
        Anonymous = new INPUT._Anonymous_e__Union { mi = new MOUSEINPUT { dwFlags = flags } },
    };

    private unsafe LRESULT HookProc(int code, WPARAM wParam, LPARAM lParam)
    {
        if (code >= 0)
        {
            var info = (MSLLHOOKSTRUCT*)lParam.Value;

            // Our own replayed clicks (and any other injected input) pass straight through.
            if ((info->flags & PInvoke.LLMHF_INJECTED) == 0 && Take((uint)wParam.Value, info->pt))
            {
                return (LRESULT)1;
            }
        }

        return PInvoke.CallNextHookEx(HHOOK.Null, code, wParam, lParam);
    }

    /// <summary>Updates the state machine; returns <see langword="true"/> to swallow the event.</summary>
    private bool Take(uint message, System.Drawing.Point point)
    {
        lock (_gate)
        {
            switch (message)
            {
                case PInvoke.WM_RBUTTONDOWN when AltRightClick != AltRightClickMode.Off && _state == State.Idle && IsAltDown() && TakesRightClickAt(point, out var window):
                    // Alt+Right-click: the app never sees the press, so no context menu opens; the ring opens instead.
                    _rightTaken = true;
                    Post(() =>
                    {
                        MaskAltRelease();
                        AltRightClicked?.Invoke(this, new PointerClickEventArgs(point.X, point.Y, window));
                    });
                    return true;

                case PInvoke.WM_RBUTTONUP when _rightTaken:
                    _rightTaken = false;
                    return true;

                case PInvoke.WM_MBUTTONDOWN when MiddleButton && _state == State.Idle:
                    _state = State.Pending;
                    _downAt = point;
                    _tolerance = ToleranceAt(point);
                    _holdTimer = new Timer(_ => OnHeld(), null, HoldTime, Timeout.InfiniteTimeSpan);
                    return true;

                case PInvoke.WM_MOUSEMOVE when _state == State.Pending
                    && (Math.Abs(point.X - _downAt.X) > _tolerance || Math.Abs(point.Y - _downAt.Y) > _tolerance):
                    // A middle drag (autoscroll, panning): give the app its press after all.
                    Reset();
                    _state = State.PassedOn;
                    Post(() => Replay(MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEDOWN));
                    return false;

                case PInvoke.WM_MBUTTONUP when _state == State.PassedOn:
                    // Sent through the same queue as the press. Let through directly, it could overtake a press that is still
                    // waiting there, and Windows would then think the button is held down.
                    _state = State.Idle;
                    Post(() => Replay(MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEUP));
                    return true;

                case PInvoke.WM_MBUTTONUP when _state == State.Pending:
                    // A quick click: the app gets the whole click.
                    Reset();
                    Post(() => Replay(MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEDOWN, MOUSE_EVENT_FLAGS.MOUSEEVENTF_MIDDLEUP));
                    return true;

                case PInvoke.WM_MBUTTONUP when _state == State.Triggered:
                    _state = State.Idle;
                    Post(() => Released?.Invoke(this, EventArgs.Empty));
                    return true;

                default:
                    return false;
            }
        }
    }

    /// <summary>The movement allowed while holding, in physical pixels: the same distance on screen at every display scale.</summary>
    private static int ToleranceAt(System.Drawing.Point point)
    {
        var monitor = PInvoke.MonitorFromPoint(point, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        return PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Succeeded
            ? Math.Max(MoveTolerance, (int)(MoveTolerance * dpi / 96))
            : MoveTolerance;
    }

    /// <summary>
    /// The top-level window at <paramref name="point"/> that a click would have brought to the front; 0 for HaloDesk's own
    /// windows, the taskbar and windows that never take the focus (on-screen keyboards).
    /// </summary>
    private static unsafe nint WindowToActivate(System.Drawing.Point point)
    {
        var root = PInvoke.GetAncestor(PInvoke.WindowFromPoint(point), GET_ANCESTOR_FLAGS.GA_ROOT);
        uint pid;
        if (root.IsNull || (PInvoke.GetWindowThreadProcessId(root, &pid) != 0 && pid == (uint)Environment.ProcessId))
        {
            return 0;
        }

        var style = (WINDOW_EX_STYLE)PInvoke.GetWindowLong(root, WINDOW_LONG_PTR_INDEX.GWL_EXSTYLE);
        return style.HasFlag(WINDOW_EX_STYLE.WS_EX_NOACTIVATE) || ClassName(root) is "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" ? 0 : root;
    }

    private static unsafe string ClassName(HWND window)
    {
        Span<char> buffer = stackalloc char[32];
        fixed (char* p = buffer)
        {
            var length = PInvoke.GetClassName(window, p, buffer.Length);
            return new string(buffer[..Math.Max(length, 0)]);
        }
    }

    private static bool IsAltDown() => (PInvoke.GetAsyncKeyState((int)VIRTUAL_KEY.VK_MENU) & 0x8000) != 0;

    /// <summary>
    /// Whether Alt+Right-click at <paramref name="point"/> opens the ring: over Explorer and the Desktop, or anywhere, but never
    /// over HaloDesk's own windows.
    /// </summary>
    private unsafe bool TakesRightClickAt(System.Drawing.Point point, out nint window)
    {
        var root = PInvoke.GetAncestor(PInvoke.WindowFromPoint(point), GET_ANCESTOR_FLAGS.GA_ROOT);
        window = root;
        uint pid;
        if (root.IsNull || (PInvoke.GetWindowThreadProcessId(root, &pid) != 0 && pid == (uint)Environment.ProcessId))
        {
            return false;
        }

        if (AltRightClick == AltRightClickMode.Everywhere)
        {
            return true;
        }

        return ClassName(root) is "CabinetWClass" or "ExploreWClass" or "Progman" or "WorkerW";
    }

    /// <summary>
    /// Taps an unassigned key so that letting go of Alt does not open the window's menu bar (Alt alone toggles it).
    /// </summary>
    private static void MaskAltRelease()
    {
        const ushort Unassigned = 0xE8;
        Span<INPUT> inputs = stackalloc INPUT[2];
        inputs[0] = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD, Anonymous = new INPUT._Anonymous_e__Union { ki = new KEYBDINPUT { wVk = (VIRTUAL_KEY)Unassigned } } };
        inputs[1] = new INPUT { type = INPUT_TYPE.INPUT_KEYBOARD, Anonymous = new INPUT._Anonymous_e__Union { ki = new KEYBDINPUT { wVk = (VIRTUAL_KEY)Unassigned, dwFlags = KEYBD_EVENT_FLAGS.KEYEVENTF_KEYUP } } };
        _ = PInvoke.SendInput(inputs, Marshal.SizeOf<INPUT>());
    }

    private void OnHeld()
    {
        System.Drawing.Point at;
        lock (_gate)
        {
            if (_state != State.Pending)
            {
                return;
            }

            _state = State.Triggered;
            _holdTimer?.Dispose();
            _holdTimer = null;
            at = _downAt;
        }

        Post(() => Pressed?.Invoke(this, new PointerClickEventArgs(at.X, at.Y, WindowToActivate(at))));
    }

    private void Reset()
    {
        _state = State.Idle;
        _holdTimer?.Dispose();
        _holdTimer = null;
    }

    private void Post(Action action) => _ui?.Post(_ => action(), null);

    [LoggerMessage(Level = LogLevel.Information, Message = "Mouse trigger installed")]
    private static partial void LogInstalled(ILogger logger);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Installing the mouse hook failed (Win32 error {Error})")]
    private static partial void LogHookFailed(ILogger logger, int error);
}
