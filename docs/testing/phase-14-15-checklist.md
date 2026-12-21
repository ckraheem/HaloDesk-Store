# Phase 14–15 manual checklist

Existing installs keep their own `%AppData%\HaloDesk\rings.json`, so the new slices only appear on a fresh config. To try
them: rename `rings.json` (HaloDesk writes the new default), or add the slices in Settings → Rings from the action palette.

## Viewer (`view.content`)
- [ ] Copy `{"a":[1,2,{"b":null}]}` → Clipboard ring › Transform › **View**: a JSON tree, levels collapse and expand.
- [ ] Copy an XML file's text: indented and collapsible. A file with a `<!DOCTYPE … SYSTEM "file:///…">` entity shows no file content.
- [ ] Copy a README's Markdown: headings, lists, code blocks, tables render.
- [ ] Select part of a web page in Chrome/Edge → Browser ring › **View selection**: shown as rendered HTML.
- [ ] Copy an HTML email body from Outlook → View: images are blocked until **Load images**; links do nothing.
- [ ] **Source** shows line numbers; switching Text/HTML/JSON/XML/Markdown works; **Copy** copies the original text.
- [ ] `Esc` closes the viewer (also after clicking into the page). The window opens at the pointer on each monitor, 100 % / 150 %.
- [ ] Dark and light theme follow the `theme` setting.
- [ ] Copy ~800 KB of JSON (the clipboard read limit is 1 million characters): the tree page is written to
      `%LocalAppData%\HaloDesk\viewer` (large-page path), the viewer opens, and the folder is empty after closing.

## Text from screen (`capture.text`)
- [ ] Default ring › Snap › **Text**: drag over English text in an image → toast "Copied N lines", Ctrl+V pastes it.
- [ ] Small text (a tooltip, a status bar) is read correctly.
- [ ] With the Arabic OCR language installed, a slice with `"language": "ar"` reads Arabic; without it, the toast explains how to add it.
- [ ] `Esc` cancels with no toast. Works on a second monitor with a different scale.

## Color picker (`capture.color`)
- [ ] Snap › **Color**: the magnifier follows the pointer on every monitor; the hex value matches the pixel (check against Paint).
- [ ] Click copies `#RRGGBB`; a slice with `"format": "rgb"` / `"hsl"` copies those forms. `Esc` / right-click cancels.

## Transforms
- [ ] Copy `1761645792` → Transform › Encode › **Unix time** pastes a local date; copying that date and running it again gives the number back.
- [ ] Copy a JWT (with or without `Bearer `) → **Decode JWT** opens the claims in the viewer with `exp` as a local time.

## SQL ring (SSMS)
- [ ] Select cells of one column in the results grid → **IN list** → click the query window → Ctrl+V pastes `IN (…)`.
- [ ] With "Include column headers when copying" on in SSMS, the header is not in the list; NULL cells are skipped.
- [ ] Edit › **IN list (copy only)** shows "copied to the clipboard" and pastes nothing.
- [ ] Select a customer number in a query window or a results cell → Lookup › **Customer**: a new query window opens (same connection) with the query filled in; nothing runs until F5.
- [ ] Lookup › **Customers** with several cells selected builds `IN (…)`.
- [ ] Lookup › **Edit Customer** opens `%AppData%\HaloDesk\queries\customer.sql` in SSMS; add a column, save, run **Customer** again: the change is there.
- [ ] Select `C-10001` (or any reference number) → **Customer**: all three queries are filled with `'C-10001'`.
- [ ] Format SQL on `SELECT STRING_AGG(x, ',') WITHIN GROUP (ORDER BY x) FROM t` keeps `WITHIN GROUP` on one line.

## Ask AI (`ai.ask`)
- [ ] Without endpoint/model/key: the toast says to set it up in Settings → Integrations; nothing is sent.
- [ ] Settings → Integrations: set endpoint and model, **Save key**; the status says a key is saved; `settings.json` has no key.
- [ ] First **Explain** shows the confirm bubble naming the host; **No** sends nothing; **Yes** shows a progress toast, then the answer in the viewer.
- [ ] The second request does not ask again; changing the endpoint asks again.
- [ ] Cancel on the progress toast stops the request. A wrong key gives "refused the key".
- [ ] The log (`%LocalAppData%\HaloDesk\logs`) shows only the status and duration: no code, key or answer.

## Ring editor palette
- [ ] Settings → Rings: the Actions list has two groups, **Not in this ring yet** and **Already in this ring**, with counts.
- [ ] An action in the ring shows where it is (e.g. "✓ In this ring: Transform › Encode ›"), and "2×" when it is used twice.
- [ ] Add an action, remove a slice or switch rings: the groups and "uses N of M actions" update at once.
- [ ] **Hide actions already in this ring** leaves only the ones you can add.

## Dev ring: the project of each window
- [ ] Open two solutions in two Visual Studio windows. Dev ring › **Build** in each: the toast says "Running dotnet build in
      <that solution's folder>", and each builds its own solution. Same while one of them is debugging.
- [ ] Git › **Pull** (asks first): the confirm bubble shows `in <that solution's folder>`.
- [ ] Settings → Integrations → Project roots: add `F:\source` (and `C:\source\Shop Repo`). Two VS Code windows on two
      folders: **Status** reports each folder's own branch.
- [ ] With `"window.title": "${activeEditorShort}${separator}${rootPath}"` in VS Code, a folder outside the roots works too.
- [ ] Windows Terminal / pwsh: commands use the fallback project folder. With no fallback set, the toast explains what to set.
- [ ] Changing Project roots or the fallback folder takes effect at once (no restart).
- [ ] The log at Information level has no window titles (folders appear only at Debug).

## Release for other people (no admin)
- [ ] `./build/pack.ps1 -Version 0.2.0` succeeds with no key set, and the output never contains a key.
- [ ] On a PC without the key and without admin rights: `HaloDeskApp-win-Setup.exe` installs with no UAC prompt;
      converting a .docx to PDF shows the Syncfusion license notice. With that PC's own key set, the notice is gone.
- [ ] The portable zip, unzipped to Documents, runs the same way.
- [ ] Steps in `docs/install.md` match what the user sees (SmartScreen, tray, Settings → About → Updates).
