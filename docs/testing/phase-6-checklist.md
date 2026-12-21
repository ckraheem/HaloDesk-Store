# Manual test checklist — Phase 6 (Window Commander + Focus Dial)

The default ring now has **Window** (slot 3) and **Focus** (slot 5) submenus. If you never edited `rings.json` it was
upgraded automatically; otherwise copy them from the default file (see `docs/config-schema.md`).

## Window Commander (acceptance: Win32, WPF, UWP/WinUI)
Repeat the snap and move checks with **Notepad** (Win32), **HaloDesk's screenshot editor** or Visual Studio (WPF), and
**Calculator** or **Settings** (UWP/WinUI).
- [ ] **Left half / Right half**: the window fills exactly half of its monitor's work area. Its visible edge touches the screen edge and the taskbar, with no gap from the invisible border.
- [ ] **Top half / Bottom half** (Window → Top / bottom): same, vertically.
- [ ] **Center 70%**: centered, 70 % of the work area in each direction.
- [ ] A **maximized** window snaps to the half (it is restored first).
- [ ] Snap a window on a **second monitor**: it stays on that monitor.
- [ ] **Next monitor**: the window moves to the next monitor (left to right, wrapping) at the same relative size and position. A maximized window arrives maximized. Cross a **100 % → 150 %** pair and back: the size stays proportional and the frame lines up after the move (no growth or shrink).
- [ ] With one monitor, **Next monitor** shows "Only one monitor is connected."
- [ ] **On top**: the toast says "Always on top: on"; the window stays above others when you click elsewhere. Again: "off".
- [ ] **Opacity**: 85 % → 70 % → 100 % (a toast each time); the window becomes see-through and back to solid. At 100 % it behaves exactly as before (no redraw glitches).
- [ ] **Minimize others**: every other taskbar window minimizes; the one you were in keeps focus. Its own dialogs (e.g. Notepad's Find) stay. The toast gives the count.
- [ ] Desktop focused (click the wallpaper), then Window → Left half: a toast says to click into a window first. Nothing crashes.

## Elevated windows (acceptance)
Start Notepad **as administrator** (right-click → Run as administrator), click into it, open the ring:
- [ ] Left half, Next monitor, On top and Opacity each show the toast "…running as administrator…" and the window does not change.
- [ ] HaloDesk keeps running; no UAC prompt appears.

## Focus Dial (acceptance: survives ring close/reopen)
For quick testing set `"focusMinutes": 1, "breakMinutes": 1` in settings.json.
- [ ] Focus → **Start focus**: a toast says "Focus for 1 min, then a 1 min break". Reopen the ring: the center shows an accent arc and the remaining time ticking every second. Pause and Stop are enabled; Start is greyed out.
- [ ] In a nested ring (open Focus or Window), only the arc shows around the back arrow. While typing to search, the arc is hidden.
- [ ] Close the ring, wait, reopen it: the time has moved on (the timer did not stop with the ring).
- [ ] **Pause**: the toast shows the time left; the arc dims and shows ❚❚; the slice now reads **Resume**. Wait 30 s and reopen: the time has not moved. **Resume** continues from there.
- [ ] At the end: the toast "Focus session done (1 min). Take a 1 min break." appears without taking focus. The arc turns green for the break. After the break: "Break over…". The center goes back to the normal menu icon.
- [ ] **Stop** during a session: "Focus session stopped"; the arc disappears; no "done" toast later.
- [ ] **Focus 50 min** slice: the arc starts full and is at about 98 % after a minute.
- [ ] `"breakMinutes": 0`: no break after the session.
- [ ] `"focusMinutes": 0` shows a settings error toast and keeps the previous value.
- [ ] `"focusLog": true`: after a completed session `%LocalAppData%\HaloDesk\focus-log.csv` has a header and one row (start, end, minutes). Stopped sessions are not logged. With `false` (default) no file is written.

## Privacy
- [ ] The log mentions window actions and focus sessions without window titles or process names at Information level.
