# AGENTS.md — HaloDesk

Standing instructions for any coding agent working in this repository. Read this file fully before every session. The phased roadmap lives in `docs/PLAN.md`.

## 1. What we are building

**HaloDesk** is a Windows desktop productivity overlay. The user presses a global hotkey (or holds the middle mouse button) and a **radial menu appears at the mouse cursor**. Its rings are **context-aware**: they change based on the foreground app and the files selected in Explorer. Each slice runs an action: launch, convert files, clipboard transforms, screenshot + annotate, window management, focus timer, developer shortcuts.

Design goals, in priority order:
1. **Speed**: the ring is visible in under 100 ms after the hotkey.
2. **Muscle memory**: stable slice positions, at most 8 slices per ring, nested rings for depth.
3. **Extensibility**: every feature is an action plugin and every ring is defined in JSON.
4. **Safety**: nothing destructive or elevated runs without explicit user confirmation.

## 2. Tech stack (fixed — do not substitute without asking)

| Concern | Choice |
|---|---|
| Runtime | .NET 10 (LTS), `net10.0-windows`, WPF (Capture, App and the Actions tests target `net10.0-windows10.0.19041.0` for Windows OCR, approved in Phase 15) |
| Radial menu | HaloDesk's own `HaloRing` control in `HaloDesk.UI` (replaced Syncfusion `SfRadialMenu` in Phase 11, approved by the user) |
| MVVM | CommunityToolkit.Mvvm |
| DI / hosting | Microsoft.Extensions.Hosting (Generic Host inside WPF) |
| Logging | Serilog → `%LocalAppData%\HaloDesk\logs\` (rolling daily, 14 days) |
| Tray icon | H.NotifyIcon.Wpf |
| Storage | SQLite via Microsoft.Data.Sqlite (clipboard history); JSON for config |
| Images | Magick.NET (Q8, AnyCPU) |
| Office/PDF | PDFsharp 6.2.x (MIT; 6.5+ is AGPL, do not update) and PdfPig for PDF, Open XML SDK and ExcelDataReader for reading, the installed Microsoft Office or LibreOffice (`IOfficeApps`) for page layout and old formats |
| Audio/video | FFMpegCore (ffmpeg.exe path is configurable, not bundled by default) |
| Microsoft 365 | Dropped (Phase 9 cancelled: the Graph permissions are not available) |
| Viewer | Microsoft.Web.WebView2 (scripts off), approved in Phase 15 |
| OCR | Windows.Media.Ocr (built into Windows, no package) |
| Ask AI | `HttpClient` to an OpenAI-compatible endpoint; key with DPAPI (Phase 14) |
| Packaging/updates | MSIX for the Microsoft Store (`build/store/build-msix.ps1`) |
| Tests | xUnit v3 + AwesomeAssertions (the FluentAssertions-compatible fork) + NSubstitute |

**Before adding any package**, verify the exact NuGet package ID and that it supports .NET 10 on Windows. Record every package you add in the phase summary. Don't add packages outside this list without stating why.

### Store edition
- No commercial packages and no license keys. Check a package's license before adding or updating it, then update `THIRD-PARTY-NOTICES.md`.
- The Store installs and updates the app: no updater, no installer hooks. Data lives in the package folder (`AppPaths`).

## 3. Solution layout

```
HaloDesk.sln
src/
  HaloDesk.App/                  WPF shell: App, overlay window, tray, settings UI, DI composition root
  HaloDesk.Core/                 Pure .NET (no WPF, no Win32): abstractions, config models, ring resolver
  HaloDesk.UI/                   Shared WPF controls drawn by HaloDesk (the HaloRing radial menu); depends on Core only
  HaloDesk.Platform.Windows/     All Win32/COM interop: hotkeys, mouse hook, foreground window,
                                 Explorer selection, clipboard listener, SendInput, screen capture, monitors
  HaloDesk.Actions.Builtin/      Launch app/file/folder/URL, copy snippet, run command
  HaloDesk.Actions.Clipboard/    Clipboard history + transforms
  HaloDesk.Actions.FileConvert/  Image/Office/PDF/media conversions
  HaloDesk.Actions.Capture/      Region capture + annotation editor
  HaloDesk.Actions.Windowing/    Window layout commands
  HaloDesk.Actions.Focus/        Focus timer
  HaloDesk.Actions.Viewer/       Content viewer (WebView2): HTML, JSON, XML, Markdown
  HaloDesk.Actions.Ai/           Ask AI about selected code
tests/
  HaloDesk.Core.Tests/
  HaloDesk.Actions.Tests/
docs/
  PLAN.md
  config-schema.md
```

Dependency rule: `Core` depends on nothing. `Platform.Windows` and the `Actions.*` projects depend on `Core`. `App` depends on everything. **Actions never reference `App`.**

## 4. Core contracts (implement exactly, extend only with justification)

```csharp
public interface IRadialAction
{
    string Id { get; }                 // stable, e.g. "clipboard.formatJson"
    string Title { get; }
    string Icon { get; }               // Segoe Fluent Icons glyph, e.g. "\uE8C8"
    bool RequiresConfirmation { get; } // true for destructive/elevated/external side effects
    bool CanExecute(ActionContext context);
    Task<ActionResult> ExecuteAsync(ActionContext context,
                                    IReadOnlyDictionary<string, string> args,
                                    CancellationToken ct);
}

public sealed record ActionContext(
    string ForegroundProcessName,
    string ForegroundWindowTitle,
    nint ForegroundHwnd,
    IReadOnlyList<string> SelectedFiles,   // from Explorer/Desktop, may be empty
    string? ClipboardText,
    Point CursorScreenPosition,
    Rect MonitorWorkArea);

public sealed record ActionResult(bool Success, string? Message = null, string? OutputPath = null);
```

- Actions are registered through DI: `services.AddRadialAction<T>()`. An `IActionRegistry` resolves them by `Id`.
- **Ring definitions** are JSON (`%AppData%\HaloDesk\rings.json`) and support hot reload via `FileSystemWatcher`. A ring has: `name`, `match` rules (process names, file extensions, `allowMixedSelection`), `priority`, and `items` (up to 8). Each item has an `actionId` + `args`, or a nested `items` list.
- `IRingResolver` (in Core, unit-tested) picks the ring. Order: file-extension match on the selection → process-name match → `default` ring. Highest priority wins.
- Document the schema in `docs/config-schema.md` and ship a well-commented default `rings.json`.

## 5. Overlay behavior rules (critical for UX)

- Create the overlay window **once at startup, hidden**. Show and hide it; never construct it per invocation.
- Window: `WindowStyle=None`, `AllowsTransparency=True`, `Background=Transparent`, `Topmost=True`, `ShowInTaskbar=False`, extended style `WS_EX_TOOLWINDOW`.
- **Per-monitor DPI v2** via `app.manifest`. Center the ring on the cursor, clamped to that monitor's work area.
- **Capture the context before showing**: the foreground HWND, the process name and the Explorer selection.
- **Before executing an action, restore focus to the original window** (`SetForegroundWindow` on the captured HWND, with the `AttachThreadInput` workaround when needed). Paste and keystroke actions depend on this.
- Close on: Esc, click outside, window deactivation, or after an action runs.
- Keyboard: `1`–`8` pick a slice, Backspace goes up one ring level, and typing any letter turns the center into a search box over all registered actions.
- Gesture mode (setting): hold the hotkey or middle button, move toward a slice, release to execute.
- Open animation: scale 0.85→1 plus fade, about 120 ms. Respect the "reduce motion" setting by skipping the animation.
- Support light and dark themes, following the Windows app theme by default.

## 6. Platform / interop rules

- All P/Invoke lives in `HaloDesk.Platform.Windows`, preferably generated with **CsWin32** (`NativeMethods.txt`). No P/Invoke anywhere else.
- Global hotkey: `RegisterHotKey`, configurable, default `Alt+1`. If registration fails because of a conflict, show a tray notification and open settings. Never crash.
- Mouse trigger: `WH_MOUSE_LL` hook. Keep the callback minimal (post to the dispatcher), always call `CallNextHookEx`, and unhook on exit.
- Explorer selection: Shell COM (`ShellWindows` → the window whose HWND matches the foreground → `Document.SelectedItems()`). Handle the Desktop (`SWC_DESKTOP`). Release COM objects. Time out after 300 ms and fall back to an empty selection.
- Clipboard: `AddClipboardFormatListener`. **Skip content flagged with the `ExcludeClipboardContentFromMonitorProcessing` or `CanIncludeInClipboardHistory = 0` formats** (password managers set these).
- Single instance: a named `Mutex`. A second launch signals the first over a named pipe to open settings.
- Run at login: HKCU `...\CurrentVersion\Run`, off by default, toggled in settings.

## 7. Safety and privacy rules (non-negotiable)

- Actions with `RequiresConfirmation = true` show a small confirm bubble before running. This covers: deleting or overwriting files, running scripts or commands, anything elevated, sending messages, and calling external services.
- **Never run elevated by default.** If an action needs admin (e.g. IIS app pool recycle via `appcmd`), launch only that child process with `Verb = "runas"` after confirmation.
- File conversions **never overwrite sources**. Output goes next to the source with a suffix (`photo.webp` → `photo (converted).png`), with collision-safe numbering.
- Clipboard history stays local only. It is capped (default 200 items, 30 days) and can be cleared from tray and settings. Never log clipboard contents.
- Never log secrets, tokens, file contents or window titles at Information level or above.
- Run user-defined commands with `ProcessStartInfo` and an argument list. **No string-concatenated shell commands.**

## 8. Coding conventions

- Nullable enabled, `TreatWarningsAsErrors` true, latest C# language version, file-scoped namespaces.
- Async all the way. No `.Result` or `.Wait()`. Long-running actions run off the UI thread and report progress through a toast.
- MVVM: no logic in code-behind except pure view concerns (animation, window interop wiring).
- Every action catches its own exceptions and returns `ActionResult(false, message)`. The host shows a toast. An unhandled exception must never close the app. Add global handlers that log and continue.
- Public types get XML doc comments. Keep classes small; one action per file.

## 9. Testing and definition of done

A phase is **done** only when all of these hold:
1. `dotnet build -c Release` succeeds with **zero warnings**.
2. `dotnet test` passes. New Core logic has unit tests: ring resolver, config parsing, transforms, output-path naming.
3. The phase's acceptance criteria in `docs/PLAN.md` are met.
4. You have written a **manual test checklist** for anything that needs a human: hotkeys, multi-monitor, DPI, Explorer selection.
5. You post a phase summary: what changed, packages added, known issues, and what the user should test.

## 10. How to work

- Work **one phase at a time**. Stop at the end of each phase and wait for the user's go-ahead.
- If an API or package behaves differently than these instructions assume, check the docs, then choose the closest compliant approach and note it in the summary.
- Ask before: changing the stack, changing the core contracts, adding a dependency outside the list, or anything that touches system settings.
- Make small, logical commits with clear messages (`feat(overlay): show ring at cursor clamped to work area`).
