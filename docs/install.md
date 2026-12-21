# Installing HaloDesk

HaloDesk comes from the Microsoft Store, for your Windows account only. It never asks for administrator rights to install,
update or run. It needs Windows 10 (version 2004 or later) or Windows 11, 64-bit. The viewer uses Microsoft Edge WebView2,
which Windows 11 and up-to-date Windows 10 already have.

After the install, HaloDesk starts from the Start menu and sits in the tray (the halo icon near the clock; it may be under
the **^** arrow).

## First use

- Press **Alt+1** (or hold the middle mouse button) to open the ring at the pointer. Pick a slice with the mouse,
  `1`–`8`, or start typing to search all actions. `Esc` closes it.
- If another app already uses Alt+1, a tray notification says so and Settings opens: choose another hotkey.
- Click the tray icon (or right-click → **Open settings**) to change the hotkey, the theme and the rings, and to turn on
  **Start HaloDesk when I sign in to Windows** (off by default; it uses also listed in Windows under Settings → Apps → Startup).
- Right-click the tray icon → **Show the tour** for a short walkthrough.

## Updates

The Microsoft Store updates HaloDesk.

## Where your data is

Settings → About shows the folders. Clipboard history stays on your PC and can be cleared from the tray menu. Nothing is sent
anywhere unless you set up **Ask AI** yourself, and it asks before the first request.

## Uninstall

Settings → Apps → Installed apps → **HaloDesk** → Uninstall. This also deletes your rings, settings and clipboard history;
export the rings first (Settings → Rings) if you want to keep them.

## Things that need admin or IT

- **Actions that run elevated** (for example recycling an IIS app pool) show a Windows admin prompt. Without admin rights
  they cannot run. Everything else works normally.
- **Blocked by policy or antivirus.** HaloDesk uses a global hotkey, a low-level mouse hook (for the middle-button
  trigger) and simulated keystrokes (for paste actions), which some security tools watch for. If HaloDesk is blocked or
  quarantined, ask IT to allow the HaloDesk Store app.
- **OCR languages** other than your Windows display language are added in Settings → Time & language → Language, which
  may need IT on a managed PC.
- **Media conversions** need `ffmpeg.exe`. It is not included; put a copy in a folder of your own and set its path in
  Settings (**ffmpeg (video conversions)**).
- **Office files to PDF** need Microsoft Office or [LibreOffice](https://www.libreoffice.org) (free) on the PC.
