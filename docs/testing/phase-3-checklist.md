# Manual test checklist — Phase 3 (Clipboard Orbit)

Database: `%LocalAppData%\HaloDesk\clipboard.db`. Log: `%LocalAppData%\HaloDesk\logs`.

## Setup
- [ ] Start HaloDesk. Log shows `Clipboard history started` and `Global hotkey clipboard = Ctrl+Alt+V registered`.
- [ ] If `rings.json` was never edited, the log says it was updated and it now contains a `"Clipboard"` ring. An edited `rings.json` is left alone (add the Clipboard ring from `docs/config-schema.md` yourself).

## History ring
- [ ] Copy three different texts in Notepad. Press `Ctrl+Alt+V`: the newest is slot 1 (top), then clockwise; unused slots read "Empty"; slot 8 is **Transform**.
- [ ] Hover a slice: the tooltip shows the full text (up to 400 characters) and "Shift+N pins or unpins".
- [ ] Pick slot 2: that text is pasted into Notepad, and it moves to slot 1 next time.
- [ ] Copy the same text twice: it appears once.
- [ ] `Shift+3` pins slot 3: it gets a pin icon and moves to the front. `Shift+1` on it unpins it.
- [ ] Copy a multi-line text: the slice shows only the first line with "…".

## Privacy (acceptance)
- [ ] Copy a password from your password manager (1Password, Bitwarden, KeePass, Windows Credential Manager UI, …). It does **not** appear in the Clipboard ring.
- [ ] Search the log files for the copied texts: nothing is found (`Select-String -Path "$env:LOCALAPPDATA\HaloDesk\logs\*.log" -Pattern "<your text>"`).
- [ ] Set `"clipboardHistory": false` in `settings.json`, copy something: it is not added. Set it back to `true`.
- [ ] Set `"clipboardHistoryLimit": 3`, copy 5 items: only the newest 3 remain (plus pinned ones).
- [ ] Tray → **Clear clipboard history** → confirm: unpinned items are gone, pinned ones remain. Same from Settings → **Clear clipboard history**. Declining the confirmation clears nothing.

## Transforms (each pastes into the window you were in)
- [ ] Copy `{"a":1,"b":[1,2]}` → Transform → JSON / SQL → **Format JSON**: indented JSON is pasted. **Minify JSON** reverses it.
- [ ] Copy `{ broken` → Format JSON: error toast "not valid JSON (line 1, …)"; nothing pasted; clipboard unchanged.
- [ ] Copy `select a,b from t where x=1 and y=2` → **Format SQL**: clauses on separate lines, keywords upper-case.
- [ ] Encode → **Base64 encode** then **Base64 decode** round-trips; decoding `not base64!!` shows an error toast.
- [ ] Encode → **URL encode** / **URL decode** round-trip `a b&c=ü`. Decoding `100%` shows an error toast.
- [ ] Case → **UPPER**, **lower**, **Title Case**.
- [ ] **Trim spaces** on text with extra spaces and blank lines.
- [ ] Copy formatted text from Word or a web page → **Plain text** pastes it without formatting.
- [ ] **New GUID** pastes a new GUID each time.

## Hotkeys
- [ ] Change `"clipboardHotkey"` to `"Ctrl+Alt+B"` and save: the new hotkey opens the Clipboard ring; `""` turns it off.
- [ ] Pause HaloDesk from the tray: neither hotkey works. Unpause: both work.
