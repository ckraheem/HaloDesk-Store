# Manual test checklist — Phase 8 (Settings UI and ring editor)

Open Settings from the tray icon. Keep `%AppData%\HaloDesk\` open in Explorer to watch `rings.json`, `settings.json` and
`backups\`.

## Window
- [ ] Settings opens fully on screen, centered on the monitor under the pointer. Try it on each monitor (100 % and 150 %), and move it between them: the text stays sharp and the size follows the scale.
- [ ] Starting HaloDesk.exe a second time brings the existing Settings window forward instead of opening a second one.
- [ ] The tabs (General, Rings, Clipboard, Integrations) all show. The footer buttons open the config, logs and backups folders.

## General (auto-save)
- [ ] Click the hotkey box and press `Ctrl+Shift+F9`: the box shows it, `settings.json` updates within about a second, and the old hotkey stops working while the new one opens the ring.
- [ ] Press a key without a modifier (e.g. `Q`): it is not accepted. `Backspace` clears the clipboard and capture hotkeys; the main hotkey cannot be emptied.
- [ ] Pick a hotkey another app owns: the footer and a tray notification say it is in use, and nothing crashes.
- [ ] Focus minutes `0` or `500`: a red message, and `settings.json` keeps the old value. Fix it and the message goes away.
- [ ] Theme and reduce motion change the next ring that opens.
- [ ] Edit `settings.json` by hand while Settings is open: the fields update to the file's values.

## Mouse trigger
- [ ] Set **Mouse trigger** to "Hold middle button". Hold the middle button about a quarter second over any app: the ring opens at the pointer.
- [ ] A quick middle click still works as usual: it opens a link in a new browser tab and closes a tab when you click on it.
- [ ] Middle-button autoscroll in a browser, and middle-drag panning (e.g. in a PDF viewer or a CAD/image app), still work: moving while holding passes the press through.
- [ ] Pause HaloDesk from the tray: the middle button behaves completely normally. Resume: the trigger works again.
- [ ] Set it back to Off: holding the middle button does nothing special.

## Gesture mode
- [ ] Turn on **Gesture mode**. Hold the hotkey, move the pointer toward a slice and release: that slice runs.
- [ ] Hold, then release without moving: the ring stays open and works with clicks and number keys.
- [ ] With the mouse trigger on: hold the middle button, move toward a slice and release: the slice runs. Toward a submenu: the submenu opens.
- [ ] Gesture mode off: holding and releasing the hotkey just leaves the ring open, as before.

## Run at login
- [ ] Turn **Run at login** on. In `regedit`, `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` has a `HaloDesk` value with the quoted path to HaloDesk.exe. Task Manager → Startup apps lists it.
- [ ] Sign out and in: HaloDesk starts, and Task Manager → Details → "Elevated" says **No**.
- [ ] Turn it off: the value is gone.

## Clipboard
- [ ] Limits are validated like the General fields (`0` or `20000` shows a message).
- [ ] Add `notepad` to **Excluded apps** (type and press `Enter`). Copy text in Notepad: it does not appear in the Clipboard ring. Copy in another app: it does. Remove the chip: Notepad copies are recorded again.
- [ ] **Clear history** asks first and keeps pinned items.

## Integrations
- [ ] **Browse…** for ffmpeg sets the path. A wrong path makes the media conversions report that ffmpeg was not found.

## Ring editor (acceptance: round-trip with no data loss; invalid edits blocked inline)
- [ ] The ring list shows every ring from `rings.json`; the preview matches the real ring's slice order (slice 1 at 12 o'clock, going clockwise).
- [ ] Rename a ring, change its priority, add an extension chip (`.md`) and a process chip, and toggle "use for mixed selections". **Save**: `rings.json` contains the changes, a backup appears in `backups\`, and the toast "Rings reloaded" shows. Open the ring in a matching context: it is used.
- [ ] Drag an action from the palette onto a slice: it replaces that slice. Drag one onto empty space: it is added. Double-click an action: it is added. Type in the palette's search box: the list filters.
- [ ] Drag a slice in the preview to another position, and use ↑/↓: the order changes, and after Save the real ring has the same order.
- [ ] **Add submenu**, **Open submenu**, add actions inside it, then go back with the breadcrumb or **Up**. A submenu inside a submenu is allowed; a third level is not offered.
- [ ] Select a `cmd.run` slice, edit an argument and add a new one. Save, then open `rings.json`: the args are there, and nothing else in the slice changed.
- [ ] Add a ninth slice: "A ring holds at most 8 slices" shows, and Save is disabled. Remove one and Save works again.
- [ ] Empty a ring's name: "The ring needs a name." shows and Save is disabled. A duplicate name, or a new ring without a process or extension chip, is also reported.
- [ ] **New ring**, **Duplicate**, **Delete** work; the `default` ring cannot be deleted, renamed or given match rules.
- [ ] **Revert** throws away unsaved edits. Close the window with unsaved edits: you are asked to save, discard or cancel.
- [ ] Round trip: Save without changes, then compare `rings.json` with the newest backup. Every ring, slice, arg, icon and match rule is still there (only the comments are gone).
- [ ] With unsaved edits, edit `rings.json` in Notepad: a banner offers to reload. **Reload** shows the file's version.
- [ ] Save 12 times: `backups\` keeps the newest 10 rings backups.

## Import / export
- [ ] **Export ring…** writes one ring; **Export all…** writes every ring. Both files open as valid JSON.
- [ ] **Import…** the exported file: rings that already exist come back as `Name (imported)`; nothing is saved until you press Save.
- [ ] Import a file that is not a rings file: an error message, and the editor is unchanged.

## Privacy
- [ ] The log says "Saved rings.json from the Settings window" (and the same for settings.json), but never clipboard text, window titles or argument values.
