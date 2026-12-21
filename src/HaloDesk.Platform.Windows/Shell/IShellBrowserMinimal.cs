using System.Runtime.InteropServices;

namespace HaloDesk.Platform.Windows.Shell;

/// <summary>
/// Minimal <c>IShellBrowser</c> declaration. CsWin32 cannot generate <c>IShellBrowser</c>/<c>IShellView</c> for AnyCPU builds
/// (PInvoke005), so the vtable is declared by hand; only <c>GetWindow</c> and <c>QueryActiveShellView</c> are called.
/// The slot order must match shobjidl_core.h exactly.
/// </summary>
[ComImport]
[Guid("000214E2-0000-0000-C000-000000000046")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellBrowserMinimal
{
    // IOleWindow
    [PreserveSig]
    int GetWindow(out nint hwnd);

    [PreserveSig]
    int ContextSensitiveHelp(int enterMode);

    // IShellBrowser (unused slots keep the vtable layout)
    void InsertMenusSB();

    void SetMenuSB();

    void RemoveMenusSB();

    void SetStatusTextSB();

    void EnableModelessSB();

    void TranslateAcceleratorSB();

    void BrowseObject();

    void GetViewStateStream();

    void GetControlWindow();

    void SendControlMsg();

    [PreserveSig]
    int QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object? shellView);
}
