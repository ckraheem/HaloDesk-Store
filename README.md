# HaloDesk

A Windows productivity overlay: press a global hotkey (or hold the middle mouse button) and a context-aware radial menu
opens at the mouse pointer. Its rings change with the app in front and the files selected in Explorer: launch apps and
folders, convert files, transform the clipboard, take and mark up screenshots, arrange windows, run a focus timer and run
developer commands.

Standing rules for contributors and agents are in [`CLAUDE.md`](CLAUDE.md) (also linked from `AGENTS.md`). The roadmap is in
[`docs/PLAN.md`](docs/PLAN.md). The full reference for rings, actions and settings is
[`docs/config-schema.md`](docs/config-schema.md) (also opened by Settings → About → **Open the guide**).

This is the **Microsoft Store edition**. It has no phone companion and no Syncfusion: every library in it is free and open
source, so no license key is needed.

**[Get HaloDesk from the Microsoft Store](https://apps.microsoft.com/detail/9NRG8K9P5328)**: free, for Windows 10 and 11, and
the Store keeps it up to date. You can also build it yourself, see below.

![A ring of window tools at the mouse pointer](docs/store/screenshots/1-ring.png)

| Convert the files you selected | Mark up a screenshot |
|---|---|
| ![The ring for image files in Explorer](docs/store/screenshots/2-file-ring.png) | ![The screenshot editor](docs/store/screenshots/4-screenshot-editor.png) |

**Office files:** HaloDesk reads `.docx`, `.xlsx` and `.xls` itself for text, Markdown, HTML and CSV. Turning Word, Excel and
PowerPoint files into PDF or pictures, and writing DOC, RTF, ODT or XLSX, is done by the Microsoft Office on the PC, or by
[LibreOffice](https://www.libreoffice.org) (free) if there is none. The PDF tools need neither.

## Use

| Do this | What happens |
|---|---|
| `Alt+1` | The ring opens at the pointer. Which ring depends on the app in front and the files selected in Explorer. |
| Move the pointer | The slice it points at fills with the accent color and pops out; a dot on the outer orbit follows the pointer, and the center says what that slice does. Resting on a › slice opens it. Arrow keys move around the ring too. |
| Click a slice, or press `1`–`8` | Runs it (slice 1 is at 12 o'clock, then clockwise). Slices marked › open a smaller ring; `Backspace` or the center goes back. |
| Type a letter | Searches every action; `Enter` runs the first match. |
| `Esc`, click outside | Closes the ring. |
| `Alt+2` | The **Clipboard ring**: recent copies (pick one to paste, `Shift`+number to pin) and text transforms. |
| `Alt+3` | Region screenshot, then an editor to mark it up, copy or save. |
| Hold the middle button | Opens the ring too, once turned on in Settings (a quick middle click still works as usual). |
| Gesture mode (Settings) | Hold the hotkey or middle button, move toward a slice, release to run it. |
| Alt+Right-click a file (Settings) | The ring for that file opens instead of the context menu. |

- **Rings that follow you:**
  - Selected files in Explorer get their own ring. **Images** (also HEIC, JPEG XL, SVG, PSD, TGA): convert, your presets, resize, grayscale, strip metadata, combine into
    one PDF. **Word:** PDF, DOCX, text, Markdown, HTML, RTF, ODT. **Excel:** PDF, CSV or Markdown per sheet, XLS → XLSX.
    **PowerPoint:** PDF, a PNG per slide. **PDF:** merge, split, rotate, page numbers, extract text. **Video:** MP3,
    720p MP4, GIF. Originals are never overwritten: output goes next to them as `name (converted).ext`.
  - **Visual Studio, VS Code, Rider, terminals:** the Dev ring runs `dotnet build`, `run`, `test`, `restore`, `watch`,
    `format`, Release build, publish, pack, clean and git pull, fetch, status, stash in the project of the window you are in
    (Settings → Integrations).
  - **SSMS:** the SQL ring formats the selected SQL in place, turns a column of values into an `IN (…)` list, toggles
    comments, and pastes templates (transaction, TRY/CATCH, CTE, paging, batch delete…), health checks (running queries,
    blocking, top CPU, waits, table sizes, fragmentation, missing indexes, backups) and find queries (column, table, text in
    procedures, dependencies).
  - Everything else gets the main ring: copy text from the screen, screenshots, window layout, focus timer, ready replies, paste without formatting, folders and data tools.
- **Safety:** commands that change files and clearing history show a confirm bubble first. HaloDesk never runs anything
  as administrator.
- **Privacy:** clipboard history stays on this PC (in the app's own data folder), is capped (200 items, 30 days by
  default), skips content password managers mark as private, and skips apps you exclude. Logs never contain clipboard text,
  window titles or command arguments.

## Make your own ring

![Adding a slice: press +, type the text, choose an icon](docs/store/make-a-ring.gif)

Start HaloDesk a second time (or right-click its tray icon and pick **Open settings**), then go to **Rings**.

1. **Pick a ring**, or press **New**. For a new ring, choose the apps or the kinds of files it should open for.
2. **Press +** next to what you want, for example *Paste a text*, *Open a website* or *Start a program*. A ring has room for
   eight; *Add submenu* makes room for more.
3. **Fill in what is asked.** You only type the text or address itself; programs, folders, formats and times are lists. A yellow
   note says what is still missing.
4. **Choose a name and an icon.** The name fills itself in, and the icon list has every Windows icon with a search.
5. **Press Save.** The ring works at once.

Click any slice to see when it helps, how to use it step by step, and an example. The editor looks like this from version 1.0.1.

Right-click the tray icon for **Open settings**, **Pause HaloDesk**, **Clear clipboard history**, **Show the tour**
and **Exit**.

## Settings

Settings (tray → Open settings) follow the light or dark theme and save as you type:

- **General:** hotkeys (click a box and press the keys; if nothing happens, another app owns that combination), mouse trigger, gesture mode, theme, reduce motion (turns off the
  ring's animations), start with Windows, screenshot folder, focus and break lengths.
- **Rings:** a ring editor with a live preview. Press **+** on something a slice can do, then pick from lists, choose files and
  apps with a button, and choose an icon: no argument names to learn. Reorder, nest submenus, say when a ring opens, import
  and export. **Save** writes `rings.json` and keeps the previous file in `backups\`.
- **Presets:** named image settings (format, quality, fit-within size, DPI, grayscale, metadata, background, folder and file
  name) shown on the Images ring under Presets ›, and **watch folders** that convert images as they land in a folder.
- **Clipboard:** history on or off, limits, apps never recorded, clear.
- **Integrations:** ffmpeg path (for the video conversions) and image quality.
- **About:** version, where your data is, the tour and the guide.

The files live in the config folder (Settings has a button for it) and can be edited by hand too (`rings.json`, `settings.json`, `presets.json`, with comments); a
saved change applies within half a second, and a mistake keeps the last good version and shows the line number.

## Build and test

Requires the .NET 10 SDK on Windows.

```bash
dotnet build -c Release
```

```bash
dotnet test -c Release
```

Tests run on Microsoft.Testing.Platform (opted in via `global.json`). For a quick run without installing, start
`src/HaloDesk.App/bin/Release/net10.0-windows10.0.19041.0/HaloDesk.exe`. A copy run like this uses `%AppData%\HaloDesk` and
`%LocalAppData%\HaloDesk`; set the environment variable `HALODESK_DATA` to a folder to keep test runs apart from them.

The tests that drive Microsoft Office are skipped where it is not installed.

If your machine has more than one NuGet source, the repository's `nuget.config` restores everything from nuget.org. If you
must restore through an internal mirror, change the source URL in `nuget.config`.

### Build the Store package

```powershell
./build/store/build-msix.ps1
```

This writes `artifacts\store\HaloDesk.msix`, unsigned: the Store signs it after the upload. Before the first upload, copy the
product identity from Partner Center into `build/store/identity.json`, and raise `Version` there for every upload. To try the
package, turn on Developer Mode in Windows and run
`Add-AppxPackage -Register artifacts\store\stage\AppxManifest.xml`.

### Continuous integration

[.github/workflows/ci.yml](.github/workflows/ci.yml) builds the solution and runs the tests on every push and pull request.
It needs no secrets.

## Logs

`logs` in the app's data folder (daily files, 14 days). Settings has a **Logs** button.

## How it was built

Built by Mohammed Raheem with Claude Code as the AI coding agent. The agent's working rules are in [`CLAUDE.md`](CLAUDE.md).

## License

[MIT](LICENSE) for the code in this repository. The libraries keep their own licenses: see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md). PDFsharp stays on 6.2.x, the last MIT version; from 6.5 it is AGPL.
