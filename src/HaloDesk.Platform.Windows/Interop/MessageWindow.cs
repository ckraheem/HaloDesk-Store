using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace HaloDesk.Platform.Windows.Interop;

/// <summary>
/// A hidden message-only window owned by the UI thread. It receives <c>WM_HOTKEY</c> and serves as the clipboard owner.
/// The UI thread's message loop (the WPF dispatcher) dispatches messages to it.
/// </summary>
public sealed class MessageWindow : IDisposable
{
    private const string ClassName = "HaloDesk.MessageWindow";
    private static readonly WNDPROC WndProcDelegate = WndProc; // Rooted for the lifetime of the process.
    private static MessageWindow? _instance;

    private readonly HWND _hwnd;
    private bool _disposed;

    /// <summary>Initializes a new instance of the <see cref="MessageWindow"/> class. Call on the UI thread.</summary>
    public unsafe MessageWindow()
    {
        if (_instance is not null)
        {
            throw new InvalidOperationException("Only one message window may exist.");
        }

        var hInstance = PInvoke.GetModuleHandle((string?)null);
        fixed (char* className = ClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = WndProcDelegate,
                hInstance = (HINSTANCE)hInstance.DangerousGetHandle(),
                lpszClassName = className,
            };

            if (PInvoke.RegisterClassEx(in wc) == 0)
            {
                throw new Win32Exception(Marshal.GetLastPInvokeError());
            }

            _hwnd = PInvoke.CreateWindowEx(
                0,
                className,
                className,
                0,
                0,
                0,
                0,
                0,
                HWND.HWND_MESSAGE,
                HMENU.Null,
                (HINSTANCE)hInstance.DangerousGetHandle(),
                null);
        }

        if (_hwnd.IsNull)
        {
            throw new Win32Exception(Marshal.GetLastPInvokeError());
        }

        _instance = this;
    }

    /// <summary>Raised on the UI thread for every message the window receives.</summary>
    internal event MessageHandler? Message;

    /// <summary>Handler for window messages; return <see langword="true"/> if handled.</summary>
    /// <param name="msg">Message id.</param>
    /// <param name="wParam">WPARAM.</param>
    /// <param name="lParam">LPARAM.</param>
    /// <returns>Whether the message was handled.</returns>
    internal delegate bool MessageHandler(uint msg, nuint wParam, nint lParam);

    /// <summary>Gets the native window handle.</summary>
    public nint Handle => _hwnd;

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        PInvoke.DestroyWindow(_hwnd);
        PInvoke.UnregisterClass(ClassName, PInvoke.GetModuleHandle((string?)null));
        _instance = null;
    }

    private static LRESULT WndProc(HWND hwnd, uint msg, WPARAM wParam, LPARAM lParam)
    {
        try
        {
            var handler = _instance?.Message;
            if (handler is not null && hwnd == _instance!._hwnd && handler(msg, wParam.Value, lParam.Value))
            {
                return new LRESULT(0);
            }
        }
#pragma warning disable CA1031 // An exception must never unwind into native code.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Trace.TraceError("MessageWindow handler failed: {0}", ex);
        }

        return PInvoke.DefWindowProc(hwnd, msg, wParam, lParam);
    }
}
