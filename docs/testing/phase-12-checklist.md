# Manual test checklist — Phase 12 (Dev, SQL and document rings; Alt+Right-click)

If you never edited `rings.json`, it is upgraded to the new rings. If you did, use **Settings → Rings → Import** with
`src/HaloDesk.Core/Config/Defaults/rings.json` from the repository to pick the ones you want.

## Dev ring (.NET and git)
- [ ] Settings → Integrations → **Project folder**: Browse to a repo that has a `.sln` or `.csproj`. A relative path such as `repos` shows a red message and is not saved.
- [ ] Without a project folder: Dev → Build shows "Set your project folder first: Settings → Integrations → Project folder." and nothing runs.
- [ ] In VS Code or Visual Studio, open the ring → **Build**: no question; a progress toast, then "dotnet build finished: …" (or "failed (exit code 1): …" with the last error line).
- [ ] **Test** and **Restore** work the same way. **Run** and **Watch** open a console window that stays while the app runs.
- [ ] **Git ›**: Fetch and Status run without asking (Status shows the branch line). **Pull**, **Stash** and **Stash pop** ask first and show the exact command and folder in the bubble.
- [ ] **Release ›**: Build Release runs without asking. Publish, Pack and Clean ask first.
- [ ] **Format** asks first, then runs `dotnet format`.
- [ ] A command that takes longer than its timeout is stopped, and the toast says so.
- [ ] The removed actions are gone: the action palette in Settings → Rings has no PowerShell script, Run as administrator or Tail log, and the Integrations page has no log viewer.

## SQL ring (SSMS)
- [ ] In SSMS the ring is **SQL**, not Dev.
- [ ] Select a messy query → **Format**: the selection is replaced by the formatted query (one clause per line, upper-case keywords). Ctrl+Z in SSMS undoes it.
- [ ] Copy a column of IDs from a results grid, select them in the editor (or paste them first) → **IN list**: you get `IN (1, 2, 3)`. Do the same with names: `IN ('a', 'O''Brien')`.
- [ ] Select some lines → **Comment** adds `-- `. Do it again and the comments are removed.
- [ ] **UPPER** upper-cases the selection.
- [ ] **Templates ›**: each one pastes at the cursor with proper line breaks. Transaction ends with ROLLBACK, so running it changes nothing.
- [ ] **Health ›**: Running now, Blocking, Top CPU, Waits, Table sizes, Fragmentation, Missing indexes and Backups each paste a query that runs on SQL Server 2016+ without edits, and returns rows on a busy server.
- [ ] **Find ›**: Column, Table, Text in code and Used by paste queries with an obvious placeholder (`'%Name%'`, `'TableName'`).
- [ ] With nothing selected, Format shows an error toast and nothing in the editor changes.

## Documents
Select files in Explorer and open the ring (outputs appear next to the source; the source never changes):
- [ ] **Word** ring: PDF, DOCX (from .doc/.rtf), Text, Markdown, HTML, and More › RTF, ODT, DOC. Open each output: the text and headings are there. DOCX from a .docx shows "already .docx".
- [ ] **Excel** ring: CSV gives one file per sheet named after the sheet (a single-sheet workbook gives `(converted).csv`), and opens correctly in Excel with UTF-8 characters intact. Markdown gives tables. XLSX converts an old .xls.
- [ ] **PowerPoint** ring: Images gives `deck (slide N).png` for every slide, looking like the slides.
- [ ] **PDF** ring: Rotate › 90° clockwise, 180° and 90° counter-clockwise. Page numbers puts "Page N of M" at the bottom. Extract text gives a `.txt`; a scanned PDF says it has no text.
- [ ] **Images** ring → **One PDF** with 3 photos (portrait and landscape, a WEBP or HEIC): one PDF, in name order, each page shaped like its photo and not sideways.
- [ ] Office files and PDFs selected together get the **Documents** ring (To PDF, Merge PDFs).
- [ ] 20 files at once: one progress toast, and Cancel stops the rest. Opening the ring meanwhile shows the progress in the center.

## Alt+Right-click
- [ ] Settings → General → **Alt+Right-click**: "Files in Explorer and on the Desktop".
- [ ] In Explorer, hold Alt and right-click a PDF that is **not** selected: the PDF ring opens at the pointer for that file (the center shows its name), and no context menu appears. The Explorer selection does not change.
- [ ] Select 3 images, then Alt+Right-click one of them: the Images ring opens for all 3 ("3 JPG").
- [ ] Alt+Right-click a file on the Desktop: the same works there. At 150 % scaling and on the second monitor, the right file is picked.
- [ ] Alt+Right-click empty space in a folder: the ring opens for the current selection, or the main ring if nothing is selected.
- [ ] Letting go of Alt afterwards does not open Explorer's menu bar.
- [ ] A **plain** right-click anywhere still shows the normal context menu. Alt+Right-click in other apps (with "Explorer" chosen) reaches the app as usual.
- [ ] "Everywhere": Alt+Right-click over a browser opens the ring there. "Off": nothing happens. Pausing HaloDesk from the tray also turns it off.
- [ ] Alt+Right-click on a background Explorer window brings it to the front and opens the ring for the file under the pointer.

## Fixes after Phase 12 (hotkey boxes, ring size, icon)
- [ ] Settings → General → click **Open the ring**: the line under the boxes says "Recording: …". Press the *current* ring hotkey: it is recorded (the ring does not open).
- [ ] Press **Ctrl+Alt+Space** (or any Alt+Space combination): it is recorded or, if another app owns it, nothing happens and the box keeps working; the window's system menu never opens.
- [ ] Press a new free combination: the box shows it, the line says "… set.", the box lets go of focus, and the new hotkey opens the ring within a second (no restart).
- [ ] A plain letter shows "… alone cannot be a hotkey"; Escape does nothing; Backspace on the ring box says it always needs one.
- [ ] Set the Clipboard ring box to the ring's combination: a red message says it is already used, and nothing is saved.
- [ ] `settings.json` after a save shows `"Ctrl+Alt+H"`, not `"Ctrl+Alt+H"`.
- [ ] The ring is a little larger than before (380 instead of 340 DIPs), labels and icons a bit bigger; it still fits next to screen edges.
- [ ] The new icon (blue tile, halo ring with one lit slice) shows in the tray, the taskbar, the Settings and tour windows, the exe in Explorer and, after `build/pack.ps1`, the installer.
