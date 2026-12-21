# Manual test checklist — Phase 2 (JSON rings + context engine)

Config folder: `%AppData%\HaloDesk\` (tray → Open settings → **Open config folder**). Log: `%LocalAppData%\HaloDesk\logs`.
For ring names in the log, run the Debug build (`src/HaloDesk.App/bin/Debug/net10.0-windows/HaloDesk.exe`); it logs `Ring "<name>" opened over <process>`.

## First run and settings
- [ ] Delete (or rename) `rings.json` and `settings.json`, start HaloDesk: both are recreated with comments.
- [ ] A Phase 1 `settings.json` (`{ "HaloDesk": { "Hotkey": ... } }`) still works.
- [ ] Change `"hotkey"` in `settings.json` and save: toast "Settings reloaded. Hotkey: …"; the new hotkey opens the ring, the old one does nothing.
- [ ] Set `"theme": "Dark"` and save: the next ring and toasts are dark.
- [ ] Set `"hotkey": "Space"` (invalid) and save: error toast naming `settings.json`; the previous hotkey keeps working.

## Ring selection (acceptance)
- [ ] Explorer: select one or more `.png` files, press the hotkey: the **Images** ring (Open, Copy path, Show in folder).
- [ ] Select `.png` + `.jpg` together: Images ring. Add a `.txt` to the selection: the **default** ring (Images does not allow mixed selections).
- [ ] Select a folder only: default ring.
- [ ] Explorer with nothing selected: default ring.
- [ ] Windows 11 Explorer with **two tabs**, different selections in each: the ring follows the selection of the visible tab.
- [ ] Desktop: click an image file on the desktop, press the hotkey: Images ring.
- [ ] **Chrome** (or Edge, Firefox, Brave, Opera, Vivaldi) in the foreground: the **Browser** ring.
- [ ] Notepad, VS Code, Terminal: the default ring.
- [ ] Images ring actions: **Copy path** puts the paths on the clipboard (toast "Copied 2 paths"); **Show in folder** opens Explorer with them highlighted; **Open** opens them.
- [ ] Explorer selection is quick: no noticeable delay vs. other apps (the log line `Ring visible … ms` stays under 100 ms).

## Hot reload (acceptance)
- [ ] With HaloDesk running, change a slice title in `rings.json` and save: toast "Rings reloaded"; the next ring shows the new title. No restart.
- [ ] Add a ring for your terminal, e.g. `"match": { "processes": ["WindowsTerminal"] }`, save, press the hotkey in Terminal: your ring.
- [ ] Break the JSON (delete a comma) and save: error toast with **line and column**; the ring still opens with the previous config. Fix it and save: "Rings reloaded".
- [ ] Put 9 slices in a ring: error toast "has 9 items; at most 8 are allowed".
- [ ] Remove the `default` ring: error toast; previous config stays.
- [ ] Use an unknown `actionId`: the slice appears greyed out in its position; the others do not move.

## Nested rings
- [ ] Default ring → `6` Snippets → `1` pastes "Thanks!". Backspace and the center button go back.

## Type-to-search
- [ ] Open the ring, type `th`: a search pill appears in the center and the slices show matches ("Thanks!").
- [ ] `Enter` runs the first match (pastes "Thanks!" into the previous window).
- [ ] Number keys pick a search result.
- [ ] `Backspace` edits the query; deleting the last letter returns to the ring. `Esc` leaves search; a second `Esc` closes.
- [ ] Type `zzz`: the pill shows "zzz: no match" and nothing runs on `Enter`.
