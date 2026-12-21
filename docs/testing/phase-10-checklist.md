# Manual test checklist — Phase 10 (packaging, polish, ring look and feel)

Phase 9 (Microsoft 365) was cancelled. Build an installer first:

```powershell
./build/pack.ps1 -Version 0.1.0
```

Use a clean machine or VM for the install tests if you can. Otherwise, uninstall any earlier copy and close any HaloDesk
started from the build folder first.

## Ring look and feel
- [ ] Open the ring. It zooms and fades in, and the slices pop in one after another clockwise from 12 o'clock.
- [ ] Move the pointer around the ring. A tinted wedge and an accent arc on the rim glide from slice to slice; going from slice 8 to slice 1 glides the short way, not all the way round. The slice under the pointer grows a little. A small triangle around the center button follows the pointer.
- [ ] Pointer over the center button: no highlight. Pointer outside the ring (no gesture): no highlight.
- [ ] Open a submenu (Snap ›, Window ›). It zooms in; Backspace or the center button zooms back out.
- [ ] The center button uses the accent color (blue), not purple, in light and in dark theme. The ring has a soft shadow.
- [ ] Gesture mode on: hold the hotkey and move far outside the ring. The highlight still shows the slice that will run on release.
- [ ] Turn on Reduce motion (or Windows Settings → Accessibility → Visual effects → Animation effects off). The ring appears at once, nothing pops in, and the highlight jumps between slices instead of gliding.
- [ ] Animations feel smooth at 100 % and 150 % scaling, on both monitors.

## Settings look
- [ ] Theme Dark: Settings, all five tabs, are dark, including the hotkey boxes, chips, lists and the ring preview. Theme Light: all light. Follow Windows: changes when you switch the Windows app theme.
- [ ] Changing the theme in Settings restyles the open Settings window at once.
- [ ] Rings tab: nothing is cut off at the default window size (the buttons under the slice list are visible).
- [ ] Integrations no longer shows a Microsoft 365 section.

## First-run tour and About
- [ ] On the first start after installing, the tour opens on the monitor under the pointer. Page 1 shows your hotkey as a key. Page 2 shows the main ring's preview. Page 3 has **Open settings now**. Back and Next work, and Done closes it.
- [ ] It does not open again on the next start. Tray → **Show the tour** and Settings → About → **Show the tour** open it again (only one at a time).
- [ ] About shows the version and "Installed" (or "Running from a build folder" for a dev copy). **Open the guide** opens the reference document.

## Install, update, uninstall (acceptance)
- [ ] Run `HaloDeskApp-win-Setup.exe` (SmartScreen may warn because it is not signed). It installs without an admin prompt into `%LocalAppData%\HaloDeskApp`, creates Start menu and desktop shortcuts, and starts HaloDesk.
- [ ] Turn on **Start HaloDesk when I sign in**. `regedit` → `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` → `HaloDesk` points to `%LocalAppData%\HaloDeskApp\current\HaloDesk.exe`.
- [ ] Update from a folder feed:
  - Settings → About → Update feed: a folder such as `C:\HaloDeskFeed`. Copy everything from `artifacts\releases` (version 0.1.0) into it.
  - Run `./build/pack.ps1 -Version 0.1.1` and copy the new files into the same folder.
  - In the installed app, click **Check now**. It reports "HaloDesk 0.1.1 is ready", and the tray menu shows **Restart to update to 0.1.1**.
  - Click it. HaloDesk closes and starts again, and About shows 0.1.1.
  - The Run value still points to `...\HaloDeskApp\current\HaloDesk.exe`, and your rings and settings are unchanged.
- [ ] With **Check quietly after startup** on, restart the app after publishing another version. After about 30 s a toast says the update is ready.
- [ ] A wrong feed (`https://github.com/owner`, a relative folder): a red message in Settings, and nothing is saved. A feed that is offline: **Check now** says the check failed, and nothing crashes.
- [ ] Uninstall from Settings → Apps. The `HaloDesk` Run value is gone, nothing is left under `%LocalAppData%\HaloDeskApp`, and no shortcuts remain. `%AppData%\HaloDesk` (rings) and `%LocalAppData%\HaloDesk` (history and logs) are kept, as documented.

## Performance (report your numbers)
- [ ] After a normal day of use, the log lines "Ring visible … ms after WM_HOTKEY" stay under 100 ms.
- [ ] "Startup completed in … ms" is under 1500 on a normal start (not the first start after installing).
- [ ] Leave HaloDesk idle for a minute. Task Manager → Details → HaloDesk.exe → Memory (private working set) is well under 120 MB, and the next ring still opens instantly.
