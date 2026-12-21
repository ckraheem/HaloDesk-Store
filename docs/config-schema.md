# HaloDesk config reference

HaloDesk reads three JSON files from `%AppData%\HaloDesk\`:

| File | Purpose |
|---|---|
| `rings.json` | Which rings exist, when each one is shown, and what its slices do. |
| `settings.json` | Hotkeys, triggers, theme, clipboard and integration options. |
| `presets.json` | Image conversion presets and watch folders (see [presets.json](#presetsjson)). |

All three are created with comments on first run. Save a file and the change applies within about half a second, with no restart.
You can also edit them from **Settings** (tray icon → Settings); see [The Settings window](#the-settings-window).
Comments (`//`, `/* */`) and trailing commas are allowed. Property names are case-insensitive.

If a file has an error, HaloDesk **keeps the last good version** and shows a toast with the file, line and column
(for example `rings.json line 16, column 3: '"' is invalid after a value`). Details are also written to the log in
`%LocalAppData%\HaloDesk\logs`. If the file is invalid when HaloDesk starts, the built-in defaults are used until you fix it.

---

## rings.json

```jsonc
{
  "version": 1,
  "rings": [ /* ring, ring, ... */ ]
}
```

### Ring

| Property | Type | Required | Description |
|---|---|---|---|
| `name` | string | yes | Unique (case-insensitive). Exactly one ring must be named `default`. |
| `match` | object | yes, except for `default` | When the ring is shown. See below. |
| `priority` | integer | no (0) | When several rings match, the highest priority wins. Ties go to the ring that appears first in the file. |
| `items` | array of slices | yes | 1 to 8 slices, placed clockwise from 12 o'clock. Keys `1`–`8` follow the same order. |

### Match

| Property | Type | Description |
|---|---|---|
| `extensions` | array of strings | File extensions of the Explorer or Desktop selection, e.g. `".png"`. The leading dot is optional; case is ignored. |
| `allowMixedSelection` | boolean (false) | `false`: **every** selected file must have one of the extensions. `true`: **one** matching file is enough. |
| `processes` | array of strings | Foreground process names, e.g. `"chrome"`, `"msedge"`, `"Code"`. `.exe` is optional; case is ignored. |

A ring with both `extensions` and `processes` needs both to match.

### How the ring is chosen

When you press the hotkey HaloDesk captures the foreground window and, if it is an Explorer window or the Desktop, the
selected files (it waits at most 300 ms for Explorer; after that the selection counts as empty). Then:

1. **Selection.** If files are selected, the rings whose `extensions` match the selection are candidates. The highest
   `priority` wins.
2. **Process.** Otherwise, rings with `processes` (and no `extensions`) that list the foreground process are candidates.
   The highest `priority` wins.
3. **Default.** Otherwise the ring named `default` opens.

Folders and files without an extension never match an `extensions` rule (unless `allowMixedSelection` is on and another
selected file matches).

### Slice

A slice runs an action, opens a nested ring, or is filled at open time by a provider. It needs **exactly one** of
`actionId`, `items` or `provider`.

| Property | Type | Description |
|---|---|---|
| `title` | string | Label under the icon. Defaults to the action's title. Long titles wrap to two lines. |
| `icon` | string | A Segoe Fluent Icons code point, written as `"\uE8C8"`. Defaults to the action's icon. [Icon list](https://learn.microsoft.com/windows/apps/design/style/segoe-fluent-icons-font). |
| `subtitle` | string | Optional small second line under the title, such as `"70%"` or `"720p"`. |
| `description` | string | Optional hint shown in the ring's center while the slice is aimed at (default: "Press N"). |
| `actionId` | string | The action to run (see below). |
| `args` | object of strings | Arguments for the action (or the provider). All values are strings. |
| `items` | array of slices | A nested ring (1 to 8 slices). Nesting goes at most 3 levels deep. |
| `provider` | string | Fills `args.count` slots (1\u20138, default 1) when the ring opens. Slots count toward the 8-slice limit; unfilled slots show as "Empty". Available: `clipboard.history` (recent copies) and `image.presets` (one slice per preset in `presets.json`). |

A slice whose action is unknown, or that cannot run in the current context (for example a file action with nothing
selected), is shown greyed out in its usual position so the other slices never move.

### Actions

| `actionId` | Arguments | What it does |
|---|---|---|
| `launch.app` | `path` (exe path or a name like `notepad`), `arg1`…`argN`, `workingDirectory` | Starts an app. Each `argN` is passed as one argument; nothing is joined into a shell command. Environment variables such as `%USERPROFILE%` are expanded. |
| `launch.path` | `path` | Opens a file with its default app or a folder in Explorer. |
| `launch.url` | `url` | Opens an `http` or `https` URL in the default browser. Other schemes are refused. |
| `snippet.copy` | `text` | Puts the text on the clipboard. |
| `snippet.paste` | `text` | Puts the text on the clipboard and pastes it (Ctrl+V) into the window you were in. |
| `files.open` | — | Opens the selected files (at most 10) with their default apps. |
| `files.copyPaths` | `quote` (`"true"` to wrap paths in quotes) | Copies the selected files' full paths, one per line. |
| `files.showInFolder` | — | Opens Explorer with the selected files highlighted (not in the default rings; useful on the Desktop). |
| `files.zip` | — | Packs the selected files and folders into one ZIP next to them: `photo (zipped).zip`, or `FolderName (zipped).zip` for several. Folders keep their structure. Never overwrites: a taken name gets a number. |
| `clipboard.pasteHistory` | `id` | Pastes a clipboard history entry. Generated by the `clipboard.history` provider; you do not write it yourself. |
| `image.convert` | `format`: `png`, `jpg`, `webp`, `avif`, `jxl`, `gif`, `ico`, `bmp`, `tiff`, `pdf`; or `preset`: a preset name from `presets.json` | Converts the selected images (PNG, JPG, GIF, BMP, WEBP, TIFF, ICO, HEIC/HEIF, AVIF, JPEG XL, SVG, PSD, TGA). With `format` the output is `name (converted).ext` and JPG/WEBP/AVIF/JXL use `jpegQuality`; with `preset` the preset decides format, size, quality, folder and name. A PSD converts as its flattened image; an SVG is drawn at its own size. ICO holds 16–256 px sizes. Animated GIF/WEBP and multi-page TIFF keep their frames where the target supports it. |
| `image.resize` | `percent` (1–400, default 50) | Scales the selected images, keeping their format. |
| `image.grayscale` | — | Grayscale copies, same format. |
| `image.stripMetadata` | — | Removes EXIF (including GPS), XMP, IPTC and comments; the image is auto-rotated first. |
| `office.toPdf` | — | Converts selected Word (`.docx`, `.doc`, `.rtf`), Excel (`.xlsx`, `.xls`) and PowerPoint (`.pptx`) files to PDF, with the Microsoft Office on this PC, or [LibreOffice](https://www.libreoffice.org) (free) if there is none. |
| `pdf.merge` | — | Merges two or more selected PDFs, in file-name order, into `<first> (merged).pdf`. |
| `pdf.split` | — | Writes each page of the selected PDFs to `<name> (page N).pdf`. |
| `pdf.rotate` | `degrees`: `90` (default), `180` or `270` | Rotates every page clockwise: `<name> (rotated).pdf`. |
| `pdf.pageNumbers` | — | Adds "Page N of M" at the bottom of every page: `<name> (numbered).pdf`. |
| `pdf.toText` | — | Saves the text of each PDF as `<name> (text).txt` (scanned pages without a text layer give nothing). |
| `word.convert` | `format`: `docx`, `doc`, `rtf`, `odt`, `txt`, `html` or `md` | Converts Word documents (`.docx`, `.doc`, `.rtf`, `.odt`, …): `<name> (converted).<ext>`. Text, HTML and Markdown from `.docx` work by themselves; the other formats need Microsoft Office or LibreOffice on this PC. |
| `excel.convert` | `format`: `csv`, `md` or `xlsx` | CSV or a Markdown table for each sheet (`<name> (Sheet).csv`; one sheet gives `(converted)`), or an old `.xls` to `.xlsx` (needs Microsoft Office or LibreOffice). |
| `slides.toImages` | — | Saves every slide of a `.pptx` as a PNG: `<name> (slide N).png`. Needs Microsoft Office or LibreOffice. |
| `images.toPdf` | — | Puts all selected images into one PDF (name order, one image per page at its own size): `<first> (combined).pdf`. |
| `media.convert` | `preset`: `mp3`, `720p`, `gif` | Uses ffmpeg (`ffmpegPath`): audio track to MP3; H.264/AAC MP4 at 720p (never upscaled); GIF of the first 10 s at 12 fps, 480 px wide. Greyed out when ffmpeg is not configured. |
| `capture.region` | — | Freezes every monitor, dims it, and lets you drag a rectangle (its size in pixels is shown). `Enter` takes the whole monitor under the pointer; `Esc` or right-click cancels. Opens the result in the editor. |
| `capture.screen` | `scope`: `monitor` (default: the monitor under the cursor) or `all` (every monitor) | Captures the screen and opens it in the editor. |
| `capture.window` | — | Captures the window you were in when you opened the ring (without its invisible resize border). Fails with a toast if it is minimized or closed. |
| `capture.text` | `language` (e.g. `en-US`, `ar`; default: the Windows display languages), `output`: `view` | **Text from screen.** Drag a region as for `capture.region`; the text in it is read by the OCR built into Windows (offline) and copied to the clipboard, with a toast. Small regions are enlarged first for better accuracy. A language must have its Windows OCR feature installed (Settings → Time & language → Language). `"output": "view"` also opens the text in the viewer. |
| `capture.color` | `format`: `hex` (default, `#1E90FF`), `rgb` (`rgb(30, 144, 255)`) or `hsl` | **Pick color.** Freezes every monitor with a magnifier at the pointer showing the pixel grid and the value; click (or `Enter`) copies the color of the pixel under the pointer. `Esc` or right-click cancels. Exact on mixed-DPI setups. |
| `view.content` | `source`: `selection` (default: the clipboard), `kind`: `auto` (default), `html`, `json`, `xml`, `markdown`, `text`, `title` | Opens the text in the **viewer** (see [The viewer](#the-viewer)). When the plain text has no format of its own but the clipboard also holds HTML (copied from a browser, Outlook or Word), the HTML is shown rendered. |
| `sql.lookup` | `query` or `queryFile`, `source` (`selection` default, or `clipboard`), `newQuery` (`false` pastes at the cursor), `pattern` | Copies the selected value (a customer number in a query window or a results cell), fills it into `query` and pastes the query into a new query window (Ctrl+N), ready for F5. **Nothing runs by itself.** Placeholders: `{value}` (a number stays bare, text is quoted), `{text}` (always quoted), `{values}` (every selected value as a list for `IN (...)`; NULLs, blanks, duplicates and a copied header are dropped). Quotes in values are doubled, so a value can never end its literal. `pattern` is a regular expression each value must match (e.g. `^\\d{8}$`). `queryFile` reads the SQL from a `.sql` file in `%AppData%\HaloDesk\queries` (or a full path) on every use, so edits apply at once; the built-in `customer.sql` and `customers.sql` are written there the first time they are used and never overwritten. |
| `sql.editQuery` | `queryFile` (optional) | Opens the query file in its default editor (normally SSMS), writing the built-in sample first if it doesn't exist yet. Without `queryFile`, opens the queries folder. |
| `ai.ask` | `prompt`: `explain` (default), `review`, `optimizeSql` or `comment`; or `instruction` (your own) with `title`; `source`: `clipboard` | **Ask AI** about the selected code (up to 30,000 characters): sends it to `aiEndpoint` and shows the answer as Markdown in the viewer (or on the clipboard). **The first request to an endpoint asks first**, naming the service; changing the endpoint asks again. Needs `aiEndpoint`, `aiModel` and a key saved in Settings → Integrations. The code, key and answer are never logged. |
| `window.snap` | `position`: `left`, `right`, `top`, `bottom` or `center` | Moves the window you were in to that half of its monitor's work area, or centers it at 70 %. A maximized window is restored first. The visible frame lines up with the screen edges (the invisible resize border is accounted for). |
| `window.nextMonitor` | — | Moves the window to the next monitor (left to right, wrapping), keeping its size and position proportional. A maximized window stays maximized. |
| `window.topmost` | — | Toggles always-on-top. |
| `window.maximize` | — | Maximizes the window, or restores it if it is maximized. |
| `window.minimizeOthers` | — | Minimizes every other app window on the taskbar; focus stays where it is. |
| `focus.start` | `minutes` (1–180), `break` (0–60) | Starts a focus session (default `focusMinutes`), followed by a break (default `breakMinutes`). Greyed out while one runs. |
| `focus.pause` | — | Pauses or resumes. Without a `title`, the slice reads "Pause" or "Resume". |
| `focus.stop` | — | Ends the session or break early (not logged). |
| `cmd.run` | `path`, `arg1`…`argN`, `workingDirectory`, `mode` (`window` or `background`), `timeout` (seconds, 1–3600, default 120), `confirm` | Runs a program. `{project}` in any value is the project of the window the ring was opened over. **Asks first** unless `"confirm": "false"`. `window`: it gets its own window and HaloDesk does not wait. `background`: no window; a toast shows the exit code and the last output line, with Cancel. See [Commands](#commands). |
| `sql.copy` | `path` (a `.sql` file, up to 1 MB) or `text` | Copies a saved query to the clipboard. |

**Conversions never overwrite anything.** Output goes next to each source with a suffix and collision-safe numbering:
`photo.webp` → `photo (converted).png`, then `photo (converted 2).png`. Other suffixes: `(half size)`, `(grayscale)`,
`(no metadata)`, `(merged)`, `(page N)`, `(rotated)`, `(numbered)`, `(text)`, `(slide N)`, `(combined)`, `(zipped)`, `(audio)`, `(720p)`. Several files are converted in parallel (CPU count − 1)
with a progress toast; **Cancel** stops files that have not started and removes partial outputs. If some files fail,
the others are still converted and the toast names the failures.

**Clipboard transforms.** Each reads the clipboard text, transforms it, puts the result on the clipboard and pastes it
into the window you were in. Add `"args": { "output": "copy" }` (or the older `"paste": "false"`) to only replace the
clipboard, with a toast, or `"output": "view"` to also open the result in the viewer. With `"source": "selection"` the
transform first copies the text selected in that window (Ctrl+C) and pastes the result over it: select SQL in SSMS, pick
Format, and the selection is formatted in place. Invalid input (for example
broken JSON) shows an error toast and leaves the clipboard unchanged.

| `actionId` | What it does |
|---|---|
| `clipboard.formatJson` / `clipboard.minifyJson` | Pretty-print (2 spaces) or minify JSON. Comments and trailing commas in the input are accepted. |
| `clipboard.formatSql` | Upper-case keywords, one clause per line, indented select lists, AND/OR and sub-queries. Strings and comments are kept. |
| `clipboard.sqlInList` | Values one per line (copied from a grid or Excel) become `IN (1, 2, 3)` or `IN ('a', 'O''Brien')`; numbers stay bare, text is quoted, blanks, `NULL` cells and duplicates are dropped, and a header row copied with the grid (one text value above only numbers) is dropped too. In SSMS, select the cells in the results grid and pick **IN list**: the list is on the clipboard (the read-only grid ignores the paste); press Ctrl+V in the query window. **Edit › IN list (copy only)** skips the paste. |
| `clipboard.sqlComment` | Comments the lines out with `-- `, or uncomments them if they all start with `--`. |
| `clipboard.base64Encode` / `clipboard.base64Decode` | UTF-8 text ↔ Base64. Decoding accepts URL-safe Base64 and missing padding. |
| `clipboard.urlEncode` / `clipboard.urlDecode` | Percent-encoding (RFC 3986). Decoding treats `+` as a space. |
| `clipboard.upper` / `clipboard.lower` / `clipboard.titleCase` | Change case (current culture). |
| `clipboard.trimWhitespace` | Trim every line, collapse runs of spaces and tabs, drop extra blank lines. |
| `clipboard.plainText` | Paste the clipboard as plain text (drops formatting). |
| `clipboard.newGuid` | Paste a new GUID (does not read the clipboard). |
| `clipboard.unixTime` | A Unix timestamp (seconds, or milliseconds with 12+ digits) becomes a local time with its offset, `2026-10-28 14:03:12 +04:00`; a date becomes Unix seconds (dates without an offset are local time). |
| `clipboard.jwtDecode` | A JSON Web Token (a leading `Bearer ` is fine) becomes formatted JSON with its `header`, `payload` and `exp`/`iat`/`nbf` as local times (marked expired or not valid yet). **The signature is not verified.** The default ring uses `"output": "view"`. |

### The viewer

`view.content`, Decode JWT, Text from screen (`"output": "view"`) and Ask AI open a window centered on the pointer that shows
**Text**, **HTML**, **JSON** (a collapsible tree), **XML** (indented, collapsible) or **Markdown** (rendered). The format is
detected and can be switched on the toolbar; **Source** shows the text itself with line numbers and **Copy** copies it. `Esc`
closes the window. The viewer uses Microsoft Edge WebView2 (part of Windows 11) with **scripts, pop-ups, downloads and link
navigation turned off**, XML DTDs ignored, and nothing loaded from the network unless you press **Load images** for that page
(HTML from mail can track when it is opened). Its browser profile is `%LocalAppData%\HaloDesk\WebView2`.

### The Clipboard ring

The ring named `Clipboard` opens with `clipboardHotkey` (default `Alt+2`) and needs no `match`. The default
version has the 7 most recent clipboard items in slots 1–7 and a **Transform** sub-ring in slot 8. Pick an item to
paste it; **Shift+number** pins or unpins it. Pinned items appear first and are never removed by the limits or by
**Clear clipboard history** (tray menu or Settings).

History is stored only on this PC, in `%LocalAppData%\HaloDesk\clipboard.db`, and is never logged. Text copied from
apps that mark it private (password managers use the `ExcludeClipboardContentFromMonitorProcessing`,
`CanIncludeInClipboardHistory = 0` or `Clipboard Viewer Ignore` clipboard formats) is never recorded.

### Example

```jsonc
{
  "version": 1,
  "rings": [
    { "name": "default", "items": [ { "title": "Notepad", "actionId": "launch.app", "args": { "path": "notepad" } } ] },
    {
      "name": "Code",
      "priority": 5,
      "match": { "processes": [ "Code", "devenv" ] },
      "items": [
        { "title": "Repo", "icon": "\uE8B7", "actionId": "launch.path", "args": { "path": "E:\\source" } },
        {
          "title": "Git",
          "icon": "\uE8A4",
          "items": [
            { "title": "status", "actionId": "snippet.paste", "args": { "text": "git status" } },
            { "title": "pull", "actionId": "snippet.paste", "args": { "text": "git pull --rebase" } }
          ]
        }
      ]
    }
  ]
}
```

Remember that backslashes in JSON strings are written twice: `"E:\\source"`.

---

## settings.json

```jsonc
{
  "hotkey": "Alt+1",
  "clipboardHotkey": "Alt+2",
  "captureHotkey": "Alt+3",
  "captureFolder": "",
  "mouseTrigger": "Off",
  "gestureMode": false,
  "runAtLogin": false,
  "clipboardExcludedApps": [],
  "focusMinutes": 25,
  "breakMinutes": 5,
  "focusLog": false,
  "projectFolder": "",
  "altRightClick": "Off",
  "reduceMotion": false,
  "theme": "System",
  "clipboardHistory": true,
  "clipboardHistoryLimit": 200,
  "clipboardHistoryDays": 30,
  "jpegQuality": 90,
  "ffmpegPath": "",
  "aiEndpoint": "",
  "aiModel": ""
}
```

| Property | Type | Default | Description |
|---|---|---|---|
| `hotkey` | string | `"Alt+1"` | One or more of `Ctrl`, `Alt`, `Shift`, `Win`, plus one key: `A`–`Z`, `0`–`9`, `F1`–`F24`, `Space`, `Enter`, `Tab`, `Insert`, `Delete`, `Home`, `End`, `PageUp`, `PageDown`, `Left`, `Up`, `Right`, `Down`, `Backtick`, `PrintScreen`. A new hotkey takes effect on save. If another app owns it, a tray notification says so. |
| `mouseTrigger` | string | `"Off"` | `"Middle"`: hold the middle mouse button (about a quarter second) to open the ring at the cursor. A quick middle click still reaches the app, and moving while holding (autoscroll, middle-drag) passes through too. |
| `gestureMode` | boolean | `false` | Hold the hotkey (or the middle button), move toward a slice and release to run it. Releasing near the center leaves the ring open for clicks and keys as usual. |
| `runAtLogin` | boolean | `false` | Starts HaloDesk when you sign in, through the `HaloDesk` value under `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`. It never starts elevated. |
| `clipboardExcludedApps` | list of strings | `[]` | Process names (`.exe` optional, any case) whose copies are never recorded in the clipboard history, e.g. `[ "KeePass", "1Password" ]`. Content that password managers flag as private is skipped anyway. |
| `reduceMotion` | boolean | `false` | Turns off the ring's animations (open, slice entrance, submenu zoom, highlight glide). The Windows "Animation effects" setting is respected too. |
| `theme` | string | `"System"` | `"System"` follows the Windows app theme, `"Light"` or `"Dark"` force one. |
| `clipboardHotkey` | string | `"Alt+2"` | Opens the Clipboard ring. Same format as `hotkey`; `""` turns it off. |
| `captureHotkey` | string | `"Alt+3"` | Starts a region screenshot without opening the ring. Same format as `hotkey`; `""` turns it off. |
| `captureFolder` | string | `""` | Where **Save** puts screenshots. `""` means `Pictures\HaloDesk`. Must be a full path; environment variables work. Double the backslashes: `"%USERPROFILE%\\OneDrive\\Pictures\\Screenshots"`. |
| `focusMinutes` | number | `25` | Focus session length in minutes (1–180). |
| `breakMinutes` | number | `5` | Break that starts automatically after a focus session (0–60; `0` = no break). |
| `focusLog` | boolean | `false` | Appends each completed focus session (start, end, minutes; nothing else) to `%LocalAppData%\HaloDesk\focus-log.csv`. |
| `projectRoots` | string list | `[]` | Folders that hold your repositories, e.g. `["F:\\source"]`. When the ring opens over VS Code or Rider, the folder or solution name in the window title is looked up here, two levels down (`bin`, `obj`, `node_modules` and hidden folders are skipped). `%USERPROFILE%\source\repos`, `%USERPROFILE%\source` and the folder above `projectFolder` are always searched too. Full paths; environment variables work. Settings → Integrations → **Project roots**. |
| `projectFolder` | string | `""` | Fallback for `{project}` when the window's project cannot be found (terminals, other apps). Must be a full path; environment variables work. Settings → Integrations → **Fallback project folder**. |
| `altRightClick` | string | `"Off"` | `"Explorer"`: Alt+Right-click on a file in Explorer or on the Desktop opens the ring for that file (or for the selection it belongs to) instead of the context menu. `"Everywhere"`: Alt+Right-click opens the ring over any window. Plain right-clicks are never touched. |
| `clipboardHistory` | boolean | `true` | `false` stops recording new clipboard items (existing ones stay until cleared). |
| `clipboardHistoryLimit` | number | `200` | Most unpinned items kept (1–10000). |
| `clipboardHistoryDays` | number | `30` | Unpinned items older than this are removed (1–3650). |
| `jpegQuality` | number | `90` | Quality (1–100) for JPG, WEBP and AVIF output. |
| `ffmpegPath` | string | `""` | Path to `ffmpeg.exe` (or its folder) for the video conversions. ffmpeg is not bundled. Remember to double backslashes: `"C:\\Tools\\ffmpeg\\bin\\ffmpeg.exe"`. |
| `aiEndpoint` | string | `""` | OpenAI-compatible chat endpoint for Ask AI, e.g. `"https://api.example.com/v1"` (`/chat/completions` is added when missing; a query such as `?api-version=` is kept). Must be `https://` (`http://` only for `localhost`). `""` turns Ask AI off. The API key is **not** stored here: Settings → Integrations saves it encrypted with Windows DPAPI in `%LocalAppData%\HaloDesk\secrets`. It is sent as `Authorization: Bearer`. |
| `aiModel` | string | `""` | Model name sent with each Ask AI request. |
| `aiAcceptedEndpoint` | string | — | Written by HaloDesk after you allow sending code to `aiEndpoint` in the confirm bubble; delete it to be asked again. |

`hotkey`, `clipboardHotkey` and `captureHotkey` must all differ. A combination another app has already registered never reaches
HaloDesk: Windows gives it to that app, so pressing it in a Settings hotkey box does nothing; pick another one. While a hotkey
box records, HaloDesk's own hotkeys are paused, so the current one can be pressed and recorded.

The Phase 1 layout, with everything inside a `"HaloDesk": { ... }` object, is still accepted.

---

## presets.json

Conversion presets (named image settings) and watch folders. Edit it here or on **Settings → Presets**.

```jsonc
{
  "presets": [
    { "name": "Web JPG", "format": "jpg", "quality": 82, "maxWidth": 1920, "maxHeight": 1920, "stripMetadata": true },
    { "name": "Thumbnail", "format": "jpg", "maxWidth": 320, "maxHeight": 320, "outputFolder": "thumbnails", "fileName": "{name}" }
  ],
  "watchFolders": [
    { "folder": "%USERPROFILE%\\Pictures\\Inbox", "preset": "Web JPG", "moveOriginalsTo": "originals" }
  ]
}
```

### Preset

| Property | Type | Default | Meaning |
|---|---|---|---|
| `name` | string | required | Shown on the ring slice; unique (any case), at most 40 characters, no `\ / : * ? " < > \|`. |
| `format` | string | required | `png`, `jpg` (or `jpeg`), `webp`, `avif`, `jxl` (JPEG XL), `gif`, `bmp`, `tiff` (or `tif`), `ico` or `pdf`. |
| `quality` | number | `jpegQuality` | 1–100, for `jpg`, `webp`, `avif` and `jxl`. |
| `maxWidth`, `maxHeight` | number | none | 1–20000 px. Bigger images shrink to fit inside, keeping their shape; smaller ones are never enlarged. Either can be left out. |
| `dpi` | number | kept | 1–2400; the resolution stored in the file, e.g. `300` for print. Pixels are not changed. |
| `grayscale` | boolean | `false` | Black and white. |
| `stripMetadata` | boolean | `false` | Removes camera data, GPS location, XMP and comments. The color profile stays so colors look the same. |
| `background` | string | none | `#RRGGBB` (or `#RRGGBBAA`): fills transparent areas. JPG always fills with white when this is not set. |
| `outputFolder` | string | next to the original | A folder name such as `converted` or `web\small` (made next to the original), or a full path (environment variables work). |
| `fileName` | string | `{name} ({preset})` | The output name without extension. Tokens: `{name}` (original name), `{preset}`, `{format}` (e.g. `JPG`), `{date}` (`2026-10-23`). |

Outputs never overwrite anything: a taken name gets a number (`photo (Web JPG 2).jpg`, or `photo (2).jpg` for a name
without parentheses), and a name equal to the original is skipped. The original is never changed.

Use a preset from the **Images** ring (**Presets ›** lists them in file order) or from your own slice:
`{ "title": "Web", "icon": "", "actionId": "image.convert", "args": { "preset": "Web JPG" } }`.

### Watch folder

| Property | Type | Default | Meaning |
|---|---|---|---|
| `folder` | string | required | Full path (environment variables work). Only images directly in it are converted, not in subfolders. |
| `preset` | string | required | The preset to apply. |
| `moveOriginalsTo` | string | none | A subfolder name: after a successful conversion the original moves there (a taken name gets a number). |
| `paused` | boolean | `false` | Skips the folder for now. |

A file is converted once it has stopped changing for a second and can be opened (a copy or download has finished).
Output goes to the preset's `outputFolder`, or a `converted` subfolder when the preset has none, so it is never converted
again; a preset whose full-path `outputFolder` is the watched folder itself is refused. Results show as one toast per
burst of files. With `moveOriginalsTo`, images still in the folder when HaloDesk starts (for example ones that arrived
while it was not running) are converted too; without it, only new arrivals are, so nothing is converted twice.

---

## The Settings window

Open it from the tray icon (or by starting HaloDesk a second time). It opens centered on the monitor under the pointer.

- **General, Presets, Clipboard, Integrations** save on their own about half a second after you stop typing. An invalid value (an
  unknown hotkey, a limit out of range) shows a red message and is not saved. To change a hotkey, click its box and press
  the new combination; `Backspace` or `Delete` clears the clipboard and capture hotkeys (the main hotkey cannot be empty).
- **Rings** edits a copy of `rings.json`. Nothing is written until you press **Save**; **Revert** discards the edits, and
  closing the window with unsaved edits asks first.
  - Pick a ring on the left. Set its name, priority, the "use for mixed selections" toggle, and the process and extension
    chips (type and press `Enter`; × removes one).
  - Drag an action from the palette on the right onto a slice in the preview to replace it, or onto empty space to add it
    (double-clicking an action adds it too). Drag slices in the preview, or use ↑/↓, to reorder them. **Add submenu** nests
    a ring (two levels deep at most); **Open submenu** goes into it, and the breadcrumb or **Up** goes back.
  - The details pane edits the selected slice's title, icon and arguments.
  - A ring with no slices or more than 8, an empty or duplicate name, no process or extension chip (every ring except
    `default` needs one), or a slice without an action cannot be saved; the message says what to fix.
  - **Import…** adds the rings from another rings file (a name that already exists becomes `Name (imported)`).
    **Export ring…** and **Export all…** write the selected ring or every ring to a file you choose.
  - If `rings.json` changes on disk while you have unsaved edits, a banner offers to reload it.
- Each save copies the old file to `%AppData%\HaloDesk\backups\` first (`rings-yyyyMMdd-HHmmss-fff.json`, newest 10
  kept), then replaces the file in one step. Files written by the Settings window lose your comments apart from a short
  header; the commented version is in the backups.
- **Presets** lists the presets (with the summary their slice shows, e.g. `JPG 82% ≤1920`) and edits the selected one;
  **Add**, **Duplicate** and the arrows change the list (the order is the order on the ring). Below it, **Watch folders**:
  folder, preset, "move originals to" and paused. Number fields can be left empty.
- **Integrations → Ask AI** sets `aiEndpoint` and `aiModel`; **Save key** encrypts the API key for your Windows account
  (it never appears in `settings.json` or the log), **Remove** deletes it.
- **About** shows the version (the Microsoft Store keeps HaloDesk up to date) and where your data is.
  **Show the tour** replays the first-run tour and **Open the guide**
  opens this document.
- The window follows the `theme` setting (Fluent light or dark styles, or the Windows app theme).

---

## Using the ring

| Input | Effect |
|---|---|
| Hotkey | Opens the ring at the cursor (or closes it if open). |
| `1`–`8` | Picks a slice. |
| `Shift`+`1`–`8` | Pins or unpins a clipboard history item. |
| Typing a letter | Starts a search over every slice in every ring and every registered action; the ring shows the best 8 matches. `Enter` runs the first, `Backspace` edits, `Esc` leaves the search. |
| `Backspace` | Goes up one ring level. |
| `Esc`, click outside, hotkey again | Closes the ring. |
| Moving the pointer | The slice in the pointer's direction fills with the accent color and pops outward; an accent dot on the faint outer orbit follows the pointer. The center shows the slice's title and its hint (`description`, or "Press N"). During a gesture this shows the slice that runs on release, however far the pointer is. |
| Resting on a slice marked › | Opens that submenu after about half a second (a click opens it at once). |
| `←` `→` (or `↑` `↓`) | Moves the selection around the ring; `Enter` or `Space` runs it. |
| Clicking the center | Goes back in a submenu (or leaves the search); closes the ring at the top level. |
| Alt+Right-click a file (with `altRightClick` on) | Opens the ring at the pointer for that file, or for the whole selection if the file is part of it, instead of the context menu. |

When nothing is aimed at, the center says what the ring acts on: the selected files (`photo.jpg`, `3 JPG`, `2 folders`),
otherwise the ring's name, otherwise the app in front. A running focus session shows as an arc around the center with the
time left; a running batch job (a conversion) shows as an accent arc with "3 of 10".

The ring opens with a short zoom and fade, slices pop in one after another clockwise, and submenus zoom in (and back
out). `reduceMotion` (or Windows' "Animation effects" turned off) shows everything at once instead; the selection still
follows the pointer, without gliding. The screenshot editor's tool ring is the same ring, a little smaller.

## Commands

`cmd.run` never builds a command string and never goes through `cmd.exe`: `path`
is the program and each `argN` is passed to it as exactly one argument, so spaces, quotes, `&` or `|` in an argument are
just text. Environment variables (`%USERPROFILE%`) are expanded in every value. A program name without a folder (`git`)
is looked up on `PATH`.

Before a command runs, a **confirm bubble** appears next to the pointer. It shows the exact command line and folder.
**Run** (or `Enter`) runs it; **Cancel**, `Esc` or clicking elsewhere runs nothing. HaloDesk never runs anything as
administrator.

```jsonc
// git pull in the project folder, in the background, with a toast like "git pull finished: Already up to date."
{ "title": "git pull", "actionId": "cmd.run",
  "args": { "path": "git", "arg1": "pull", "arg2": "--ff-only", "workingDirectory": "{project}", "mode": "background" } }

// dotnet build without asking; the toast shows the last line of the build output.
{ "title": "Build", "actionId": "cmd.run",
  "args": { "path": "dotnet", "arg1": "build", "workingDirectory": "{project}", "mode": "background", "timeout": "900", "confirm": "false" } }
```

Background commands get no input (standard input is closed) and are stopped at `timeout`. Their output is shown only in
the result toast (last line) and is never logged. The default **Dev** ring (Visual Studio, VS Code,
Rider and terminals) runs `dotnet build`, `run`, `test`, `restore`, `watch`, `format`, Release build, publish, pack and clean,
and git pull, fetch, status and stash, all in the project of the window you opened the ring over:

| Window | How the project is found |
|---|---|
| Visual Studio | Asked directly for its open solution, so two Visual Studio windows build their own solutions. A Visual Studio running as administrator cannot be asked by a normal HaloDesk; its title is used instead. |
| VS Code (and Cursor, VSCodium) | The folder name in the window title, looked up under `projectRoots`. With `"window.title": "${activeEditorShort}${separator}${rootPath}"` in VS Code's settings the title holds the full path and no lookup is needed. |
| Rider | The solution name in the title, looked up under `projectRoots`. |
| Terminals, other apps | A full folder path in the title if there is one, otherwise the fallback `projectFolder`. |

The toast names the project ("Running dotnet build in HaloDesk") and the confirm bubble shows the folder, so you can see
which one a command ran in. Window titles are never logged.

## Window Commander and Focus Dial

The `window.*` actions act on the window you were in when you opened the ring. They work on ordinary desktop apps, WPF
apps and Store (UWP/WinUI) apps. Windows does not let a normal app move or restyle the windows of an app running as
administrator; for those you get a toast saying so, and nothing changes. HaloDesk never elevates itself to get around this.

The Focus Dial keeps running while the ring is closed. While a session runs, the ring's center shows the time left as an
arc (accent color for focus, green for a break, dimmed while paused), with `m:ss` in the middle at the top level. When a
session ends you get a toast, and the break starts automatically; another toast says when the break is over.

## Snap & Mark (screenshot editor)

Every capture opens in the editor at 100 % (one screenshot pixel per screen pixel) when it fits, otherwise zoomed to fit.
Annotations are stored in screenshot pixels, so the saved or copied image always has the capture's full native resolution,
whatever the zoom or the monitor's scaling. Line widths and the text size follow the scaling of the monitor the capture
came from.

**Right-click** (or `Space`, or the tool button at the bottom left) opens the tool ring at the pointer:

| Slot | Slice | Key | What it does |
|---|---|---|---|
| 1 | Crop | `C` | Drag the area to keep. Annotations are merged into the image first. |
| 2 | Text | `T` | Click to type; `Enter` places it, `Shift`+`Enter` adds a line, `Esc` discards. |
| 3 | Shapes › | `R` / `A` / `E` | Rectangle, arrow (points where you release), ellipse. |
| 4 | Pen | `P` | Freehand. |
| 5 | Highlight | `H` | Translucent yellow marker. |
| 6 | Blur | `B` | Drag an area to pixelate it (blocks of 12 px at 100 %, enough to make text unreadable). Only the screenshot is pixelated, not annotations. |
| 7 | Rotate | `Ctrl`+`R` | 90° clockwise. |
| 8 | Done › | | **Copy** (`Enter`), **Save** (PNG to `captureFolder`), **Save as** (PNG or JPEG, asks before replacing a file), **Open folder**. Copy, Save and Save as close the editor. |

In the ring, `1`–`8` pick a slice, `Backspace` or the center goes back, `Esc` closes it. Outside the ring: `Ctrl`+`Z`
undo, `Ctrl`+`Y` or `Ctrl`+`Shift`+`Z` redo, `Ctrl`+`C` copy, `Ctrl`+`S` save, `Ctrl`+`Shift`+`S` save as (these keep the
editor open), `Esc` closes. Closing with unsaved annotations asks first. The swatches in the bottom bar set the color for
shapes, pen and text.

Saved files are named `HaloDesk 2026-10-22 143005.png` (capture time), then `… (2).png` and so on; nothing is ever
overwritten without the Save dialog's own confirmation.
