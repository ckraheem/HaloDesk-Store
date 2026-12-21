# Manual test checklist — Phase 0 and Phase 1

Run the Release build. Note each result (pass/fail + notes). The log is in `%LocalAppData%\HaloDesk\logs\halodesk-YYYYMMDD.log`.
If `Ctrl+Alt+Space` is taken on your machine (log: "Win32 error 1409"), use another hotkey via `settings.json` or `--HaloDesk:Hotkey=...` (see README).

## Phase 0 — shell

- [ ] Launch: no window appears; a tray icon "H" appears; the log contains `Startup completed in … ms`.
- [ ] Launch a second time: no second `HaloDesk.exe` in Task Manager; the Settings window of the running instance opens.
- [ ] Tray right-click: **Open settings** opens the placeholder window; **Pause HaloDesk** makes the hotkey do nothing (tooltip says "paused"); unchecking it restores the hotkey; **Exit** removes the tray icon and ends the process.
- [ ] Left-click the tray icon: Settings opens.
- [ ] Hotkey conflict: set the hotkey to one another app owns (or run two tools on `Ctrl+Alt+Space`). A tray notification explains the conflict, Settings opens, the app keeps running.
- [ ] With `HALODESK_SYNCFUSION_KEY` set: no Syncfusion trial dialog; log says `Syncfusion license registered from EnvironmentVariable`. The key itself is not in the log.

## Phase 1 — overlay

### Showing and placement
- [ ] Press the hotkey: the ring appears centered on the cursor with a short scale/fade. Log line `Ring visible X ms after WM_HOTKEY` is below 100 ms.
- [ ] Slice order: 1 Notepad at 12 o'clock, then clockwise Documents, Web, Paste greeting, Copy signature, Snippets, Downloads, Calculator.
- [ ] Cursor in each corner of each monitor: the ring stays fully on that monitor and above the taskbar.
- [ ] Repeat on every monitor at **100 %**, **150 %** and **200 %** scaling (Settings → Display → Scale). The ring is the same physical size relative to text at each scale, is crisp, and the log line reports the matching `% scale`.
- [ ] Move the cursor across a monitor boundary with different scaling and open the ring on each side: no offset, no wrong size.
- [ ] While the ring is open: no taskbar button, not listed in **Alt+Tab**.
- [ ] Turn on `"ReduceMotion": true` (or Windows Settings → Accessibility → Visual effects → Animation effects off): the ring appears without animation.
- [ ] Dark mode (Settings → Personalization → Colors → app mode Dark): the ring and toasts use the dark palette.

### Closing
- [ ] `Esc` closes the ring and focus returns to the window you were in (keep typing: text goes there).
- [ ] Click anywhere outside the ring: it closes.
- [ ] Press the hotkey again while open: it closes.
- [ ] Click the center button at the top level: it closes.

### Keyboard and nesting
- [ ] `6` opens **Snippets** (3 slices, back arrow in the center). `Backspace` returns to the main ring. The center button also goes back.
- [ ] Number keys on the numeric keypad work the same as the top row.

### Actions and focus restore
- [ ] Open **Notepad**, click into the text, press the hotkey, press `4` (**Paste greeting**): "Hello from HaloDesk!" is typed into Notepad and Notepad keeps focus.
- [ ] Same in a browser text field (address bar or a textarea).
- [ ] `6` then `1` pastes "Thanks!" into the same field.
- [ ] `5` (**Copy signature**): a "Copied to clipboard" toast appears at the bottom center of the current monitor without taking focus; `Ctrl+V` pastes the signature.
- [ ] `1` starts Notepad, `8` starts Calculator, `2` opens Documents, `7` opens Downloads, `3` opens learn.microsoft.com in the default browser.
- [ ] Paste into an elevated window (e.g. Notepad "Run as administrator"): Windows blocks the input; HaloDesk must not crash (a toast or nothing; known limitation).

### Robustness
- [ ] Hold a key down / mash the hotkey quickly 20 times: no crash, no stuck ring.
- [ ] Lock and unlock the PC, then press the hotkey: still works.
- [ ] Check the log: no window titles, clipboard text or license key at Information level or above.
