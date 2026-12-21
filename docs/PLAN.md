# HaloDesk — Build Plan

Place this file at `docs/PLAN.md` in the repo. Rules, stack and contracts are in `AGENTS.md`. Each phase ends with a summary and a stop for user review.

---

## Phase 0 — Solution skeleton
**Tasks**
- Create the solution and projects as laid out in AGENTS.md §3, with `Directory.Build.props`: nullable, `TreatWarningsAsErrors`, `net10.0-windows`, `UseWPF` for the WPF projects only.
- Set up the Generic Host in `App.xaml.cs`, Serilog, global exception handlers, single-instance mutex and named pipe, and Syncfusion license registration from an environment variable or user secrets.
- Add `app.manifest` with per-monitor DPI v2.
- Add a tray icon with a menu: Open settings, Pause HaloDesk, Exit.
- Add CsWin32 to `Platform.Windows`.

**Acceptance**
- The app starts to the tray with no window and logs to `%LocalAppData%\HaloDesk\logs`.
- A second launch does not start a new process.
- The build has zero warnings.

---

## Phase 1 — Overlay + radial menu shell (MVP)
**Tasks**
- Pre-create a hidden transparent overlay window hosting `SfRadialMenu`.
- Register the global hotkey (`Ctrl+Alt+Space`, configurable). Show the ring centered on the cursor, clamped to the current monitor's work area.
- Open animation; close on Esc, click outside, or deactivation.
- Keyboard selection with `1`–`8` and Backspace to go up a level.
- Build `IRadialAction`, `ActionContext`, `IActionRegistry`, and DI registration.
- Builtin actions: `launch.app`, `launch.path` (file or folder), `launch.url`, `snippet.copy`, `snippet.paste`.
- Focus restore to the original window before executing (AGENTS.md §5).
- Add a toast notification component for action results.

**Acceptance**
- The ring appears in under 100 ms after the hotkey (measure and log it) on every monitor, at 100%, 150% and 200% scaling.
- `snippet.paste` pastes into Notepad or a browser field that had focus before the ring opened.
- No focus is stolen permanently, and no taskbar or Alt+Tab entry appears.

---

## Phase 2 — JSON rings + context engine
**Tasks**
- Config models and loader for `rings.json` and `settings.json` in `%AppData%\HaloDesk\`, with defaults written on first run.
- Hot reload with a debounced `FileSystemWatcher`. An invalid JSON file keeps the last good config and shows a toast with the error line.
- Context capture: foreground process, window title, Explorer/Desktop selection via Shell COM with a 300 ms timeout.
- `IRingResolver`: extension match, then process match, then `default`, with `priority` and `allowMixedSelection`.
- Nested rings (submenus).
- Type-to-search in the center over all actions.
- Write `docs/config-schema.md`.

**Acceptance**
- Selecting `.png` files in Explorer and pressing the hotkey shows the "Images" ring.
- In Chrome the "Browser" ring appears; elsewhere the default ring appears.
- Editing `rings.json` updates the ring without a restart.
- Ring resolver unit tests cover the extension, process, priority, mixed-selection and fallback cases.

---

## Phase 3 — Clipboard Orbit
**Tasks**
- Clipboard listener and SQLite history (text first; images optional, stored as files). Respect the password-manager exclusion formats. Cap at 200 items and 30 days.
- Clipboard ring: the outer ring shows the 8 most recent items (truncated preview, tooltip with the full text) and pastes on select. The inner "Transform" ring holds:
  - Format JSON, Minify JSON, Format SQL.
  - Base64 encode and decode.
  - URL encode and decode.
  - UPPER, lower, Title Case, Trim / collapse whitespace.
  - Paste as plain text, New GUID.
- Pin items; clear history from tray and settings.

**Acceptance**
- Each transform is unit-tested, including invalid input returning a failure result rather than throwing.
- Copying from a password manager does not appear in the history.
- No clipboard content appears in the logs.

---

## Phase 4 — File conversion ring
**Tasks**
- Images (Magick.NET): convert to PNG, JPG (quality setting), WEBP, AVIF, ICO (multi-size), BMP, TIFF, PDF. Also half size, grayscale (same format), and strip metadata.
- Office (Syncfusion): DOCX→PDF, XLSX→PDF, PPTX→PDF; merge selected PDFs, split a PDF per page.
- Media (FFMpegCore, only if the ffmpeg path is configured): MP4→MP3, video→720p MP4, video→GIF (short clips).
- Batch processing for multi-selection with a progress toast and cancel. Run in parallel with a bounded degree of parallelism (CPU count − 1).
- Output naming rules from AGENTS.md §7.

**Acceptance**
- Converting 20 mixed images completes with a progress toast and the originals untouched.
- The output-path naming function is unit-tested, including collisions.
- Media actions are hidden (`CanExecute = false`) when ffmpeg is not configured.

---

## Phase 5 — Snap & Mark (capture + annotate)
**Tasks**
- Region-select overlay across all monitors (dim the screen, drag a rectangle, show W×H), plus full-screen and active-window modes.
- Annotation editor window with a radial tool ring: crop, text, shapes (rectangle, arrow, ellipse), pen (InkCanvas), highlight, blur/pixelate, rotate, done.
- Undo and redo.
- Done sub-ring: copy to clipboard, save (PNG to a configurable folder), save as, open folder.

**Acceptance**
- Capture is correct on mixed-DPI multi-monitor setups with no offset.
- Annotations are preserved at native resolution in the saved image.

---

## Phase 6 — Window Commander + Focus Dial
**Tasks**
- Window actions on the captured foreground HWND:
  - Snap left, right, top or bottom half, and center at 70%.
  - Move to the next monitor, keeping proportional size.
  - Toggle always-on-top and cycle opacity (100/85/70%).
  - Minimize all others.
- Focus Dial: Pomodoro 25/5 (configurable). The center button shows the remaining-time arc while a session runs. Start, pause and stop; toast at the end; an optional local log of completed sessions.

**Acceptance**
- Window actions work on standard Win32, WPF and UWP/WinUI windows, failing gracefully on elevated windows, which shows a toast.
- The timer survives the ring being closed and reopened.

---

## Phase 7 — Dev Ring + command actions
**Tasks**
- Generic config-driven actions:
  - `cmd.run`: exe plus an argument list, optional working directory, `RequiresConfirmation` defaulting to true.
  - `powershell.script`: a script file path, confirmation required.
  - `file.tail`: opens the newest file matching a glob in a configurable viewer.
  - `sql.copy`: copies a saved query.
  - `elevated.run`: `runas`, always confirmed.
- Sample Dev ring in the default config: open a solution, open the SSMS saved-queries folder, copy a connection string, recycle an IIS app pool (`appcmd`, elevated, confirmed), tail today's log, `git pull` in a configured repo, open dev and prod URLs.

**Acceptance**
- Commands use argument lists (no shell concatenation).
- Every side-effecting action prompts for confirmation, and declining runs nothing.

---

## Phase 8 — Settings UI (ring editor)
**Tasks**
- Settings window with these sections:
  - **General:** hotkey recorder, mouse trigger, gesture mode, theme, reduce motion, run at login.
  - **Rings:** a list of rings with a live radial preview, inspired by the reference UI.
  - **Ring editor:** name, "use for mixed selections" toggle, extension and process chips (add/remove), and a searchable action palette on the right. Drag an action onto a slice, reorder slices, nest a submenu, edit action args.
  - **Clipboard:** limits, exclusions, clear.
  - **Integrations:** ffmpeg path, log viewer. (Microsoft 365 sign-in was dropped with Phase 9.)
- Edits write to `rings.json` (hot reload applies them) with a backup of the previous file.
- Import and export rings.

**Acceptance**
- Changes made in the UI round-trip to JSON and back with no data loss (tested).
- Invalid edits (more than 8 slices, empty name) are blocked with an inline message.

---

## Phase 9 — Microsoft 365 (cancelled)
**Not built.** The Graph permissions it needs (To Do, calendar, presence) cannot be granted in the target tenant, so the phase and the `HaloDesk.Actions.Graph` project were dropped. The original scope is kept below for reference.

**Tasks**
- MSAL with WAM broker sign-in. Minimal scopes requested per feature: `Tasks.ReadWrite`, `Calendars.Read`, `Presence.ReadWrite`.
- Actions:
  - Quick task to Microsoft To Do (with a text prompt bubble).
  - Join the next Teams meeting (from the calendar's online-meeting URL).
  - Set Teams presence to Busy / DND for the focus duration (links to the Focus Dial).
- Token cache encrypted with DPAPI.

**Acceptance**
- Works when signed in. Without consent or sign-in, the actions are hidden or show "Sign in in Settings". Nothing crashes.

---

## Phase 10 — Packaging & polish
**Tasks**
- Velopack installer and auto-update from a configurable feed (local share or GitHub Releases).
- About page, first-run tour (3 screens: hotkey, rings, settings).
- Performance pass. Targets: idle RAM under 120 MB, cold start under 1.5 s, hotkey-to-ring under 100 ms.
- Final README.

**Acceptance**
- A clean-machine install, update and uninstall leaves no orphaned Run key.
- All performance targets are measured and reported.

**Status (Phase 10):** built. Measurements are in [`performance.md`](performance.md) and the manual checks in `testing/phase-10-checklist.md`. The ring also got a pointer-following highlight, slice and submenu animations, and a themed center button; Settings and the tour use Fluent light and dark styles.

---

## Phase 11 — Ring 2.0 (own ring, unique look)
Replaces Syncfusion `SfRadialMenu` for the overlay (approved by the user on 2026-10-22; Syncfusion stays for Office/PDF). The
ring is drawn by HaloDesk itself so every part of it can be shaped and animated.

**Tasks**
- A custom-drawn ring control: flat donut with thin gaps between slices, no fixed rim band, a center disc.
- The slice under the pointer fills with the accent color and pops outward; neighbors stay put. Smooth glide between slices.
- Center label: what the ring acts on ("3 JPG", "2 files", the app name) plus a hint ("Esc to close"); the ring name in a nested level.
- Optional `subtitle` per slice in `rings.json` (e.g. "70%", "720p"), shown as a second, smaller line.
- Hover to expand: resting on a submenu slice fans its ring out (also during gestures); a click still opens it.
- Keyboard: arrow keys move the selection around the ring, Enter runs it; 1–8, Backspace, Esc and type-to-search as before.
- Progress in the ring: while a long action runs, a thin arc around the center fills (the toast stays for when the ring is closed).
- Default rings: Window ring drops Opacity (action removed) for Maximize/restore; file rings replace Show in folder with Zip.

**Acceptance**
- Every existing ring and action works as before: open, nest, search, gestures, pins, keyboard, reduce motion, both themes.
- Hotkey-to-ring stays under 100 ms; hit testing is unit-tested.

**Status:** built. The ring is `HaloRing` in the new `HaloDesk.UI` project, also used by the screenshot editor; Syncfusion `SfRadialMenu` is no longer referenced. Manual checks: `testing/phase-11-checklist.md`.

---

## Phase 12 — Dev, SQL and document rings; Alt+Right-click
**Tasks**
- Commands: keep only `cmd.run` (remove `powershell.script`, `elevated.run`, `file.tail`). A **Project folder** setting;
  `{project}` in a slice means that folder. The Dev ring runs common .NET and git commands there.
- A **SQL** ring for SSMS: format / IN list / comment / UPPER on the selection (transforms can now copy the selection first
  and paste over it), and query templates, health checks and find queries pasted at the cursor.
- More document operations with Syncfusion: Word to DOCX/DOC/RTF/ODT/TXT/HTML/Markdown, Excel to CSV/Markdown per sheet
  and XLS to XLSX, PowerPoint slides to PNG, PDF rotate / page numbers / extract text, images combined into one PDF.
  Separate Word, Excel, PowerPoint and PDF rings.
- **Alt+Right-click** (instead of Filee's drag): over Explorer or the Desktop it opens the ring for the file under the pointer
  (or the selection it belongs to) without the context menu. Off by default; `Explorer` or `Everywhere`. Plain right-clicks
  are never touched.

**Acceptance**
- Every document operation is tested on real files and never overwrites a source.
- Alt+Right-click opens the matching ring over Explorer and the Desktop at 100 % and 150 %, and plain right-clicks are untouched.

**Status:** built. Manual checks: `testing/phase-12-checklist.md`.

---

## Phase 13 — Presets, watch folders and more formats
**Tasks**
- **Presets:** named conversion settings (format, quality, resize, DPI, grayscale, keep/strip metadata, background for
  transparency, output folder, file name pattern) in `presets.json`, edited on a Presets page in Settings; slices reference
  presets (`"preset": "JPG 70%"`).
- **Watch folders:** files landing in a folder are converted with a preset; originals optionally moved to a subfolder.
- **More formats** through Magick.NET: HEIC/HEIF, JPEG XL, SVG (raster), PSD, TGA, GIF.

**Acceptance**
- Presets round-trip through JSON (tested); output naming never overwrites a source (tested).
- A watch folder converts a dropped file within a few seconds and survives restarts.

**Status:** built. Presets and watch folders live in `presets.json` (Settings → Presets); the Images ring's **Presets ›**
lists them. New outputs: JPEG XL and GIF; new inputs: JPEG XL, SVG, PSD, TGA (HEIC/HEIF and GIF were already read).
Manual checks: `testing/phase-13-checklist.md`.

---

## Phase 14 — Ask AI about selected code (optional)
In VS Code, Visual Studio and SSMS, select code and pick **Explain** (or Review, Optimize SQL) on the ring. HaloDesk copies
the selection, sends it to an OpenAI-compatible chat endpoint the user configures, and shows the answer
in a small panel next to the pointer.
- Settings: endpoint URL, model name, API key. The key is stored with Windows DPAPI (per user), never in `settings.json`,
  never logged.
- Sending code to an external service is a side effect: a confirm bubble names the service the first time (AGENTS.md §7).
- No new package: `HttpClient` and `System.Text.Json`.

**Store edition:** removed on 2026-12-21 (age rating and Store policy 11.16); the full edition keeps it. The notes below describe that edition.

**Status:** built (approved 2026-10-28). `ai.ask` in the new `HaloDesk.Actions.Ai` project; prompts Explain, Review, Optimize
SQL and Add comments (or a custom `instruction`). The answer opens as Markdown in the Phase 15 viewer. Endpoint and model in
Settings → Integrations; the key is encrypted with DPAPI in `%LocalAppData%\HaloDesk\secrets`. The confirm bubble shows once
per endpoint (`aiAcceptedEndpoint`). Ask AI › on the Dev and SQL rings. Manual checks: `testing/phase-14-15-checklist.md`.

---

## Phase 15 — Viewer, text from screen, color picker, SQL lookups
Approved 2026-10-28 from the suggestion list.

**Tasks**
- **Viewer** (`view.content`): show copied or selected HTML, JSON (tree), XML and Markdown in a window near the pointer, with
  a Source view and Copy. WebView2 with scripts, navigation, pop-ups and downloads off, and remote content blocked unless the
  user allows it for that page. Rich content copied from a browser or Outlook (the clipboard's HTML Format) is shown
  rendered. New package **Microsoft.Web.WebView2** (approved) in the new `HaloDesk.Actions.Viewer` project.
- **Text from screen** (`capture.text`): drag a region; Windows OCR (`Windows.Media.Ocr`) copies its text. Capture, App and
  the Actions tests target `net10.0-windows10.0.19041.0` for it (approved; no package).
- **Color picker** (`capture.color`): frozen screen with a magnifier; a click copies hex, rgb or hsl.
- **Unix time ↔ date** and **Decode JWT** transforms; transforms can now also `"output": "copy"` or `"view"`.
- **SQL:** `sql.lookup` fills a saved query with the selected value (customer number) and opens it in a new query window,
  ready for F5. IN list drops NULLs and a copied header row, and has a copy-only slice for the results grid. Format SQL keeps
  `WITHIN GROUP` on one line. The SQL ring is regrouped (Lookup ›, Edit ›, Ask AI ›).

**Acceptance**
- Renderers, sniffing, CF_HTML parsing, color text, timestamps, JWT, lookup templates and AI request/response handling are
  unit-tested; no page can run script or load remote content by default (tested via the page policy).
- Text from screen reads English (and Arabic with its OCR language installed) at 100 % and 150 %.

**Status:** built. Manual checks: `testing/phase-14-15-checklist.md`. The customer lookup ships with
sample queries to replace with your own.
