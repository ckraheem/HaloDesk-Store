# Manual test checklist — Phase 5 (Snap & Mark)

Start a capture with **`Ctrl+Alt+PrintScreen`** (region), or from the default ring → **Snap** → Region / Window / Screen /
All screens. If you never edited `rings.json`, it was upgraded automatically; otherwise add the Snap submenu from the
default file (see `docs/config-schema.md`). The capture settings (`captureHotkey`, `captureFolder`) work even when they are
missing from your `settings.json`.

## Region selection
- [ ] The hotkey freezes the screen: every monitor dims, the hint "Drag to select an area…" shows, the cursor is a cross. The ring and toasts are not in the screenshot.
- [ ] Drag a rectangle: the area inside stays bright, with a 1-pixel accent border and a "W × H" label above it (or inside it at the top of the screen). Any drag direction works.
- [ ] A plain click (no drag) does nothing; you can drag again.
- [ ] `Esc`, right-click and Alt+Tab each cancel without opening the editor.
- [ ] `Enter` captures the whole monitor under the pointer.
- [ ] Pressing the hotkey again while selecting does nothing (no second overlay).

## Mixed-DPI multi-monitor (acceptance)
Set up two monitors with different scaling (for example 100 % and 150 %, Settings → Display), ideally one left of or above the primary so it has negative coordinates.
- [ ] On each monitor the frozen image lines up exactly with the real screen (no shift, no blur): compare a window edge before and after pressing the hotkey.
- [ ] Select a region on the 150 % monitor around a known element (e.g. a 200 × 100 px button area measured with the label). The editor's title / status shows the same W × H, and the saved PNG has those exact pixel dimensions with no offset.
- [ ] Drag a region **across** the two monitors: the selection is continuous across the boundary, the label shows on the monitor where the drag started, and the saved image contains both parts with no seam or offset.
- [ ] **Window** mode on a window on the 150 % monitor: the image is the window without its invisible border or shadow. With a window straddling two monitors, both halves are captured.
- [ ] **Screen** captures the monitor under the cursor at its native resolution (e.g. 3840 × 2160 on a 4K monitor). **All screens** captures the full virtual screen; areas not covered by a monitor are black.
- [ ] The editor opens on the monitor where the capture was taken, at 100 % if it fits (title has no %), otherwise zoomed to fit (title shows e.g. "· 62 %").

## Annotation editor
- [ ] Right-click opens the tool ring at the pointer with 8 slices: Crop, Text, Shapes ›, Pen, Highlight, Blur, Rotate, Done ›. The active tool is highlighted. `1`–`8`, `Backspace`, the center button and `Esc` behave as described; clicking outside closes it. `Space` and the bottom-left button open it too.
- [ ] **Rectangle / Arrow / Ellipse** (`R` / `A` / `E`): a live preview while dragging; the arrow head points where you release.
- [ ] **Pen** (`P`) and **Highlight** (`H`, translucent yellow) draw freehand strokes; each stroke is one undo step.
- [ ] **Text** (`T`): click, type, `Enter` places the text where you typed it (no visible jump); `Shift`+`Enter` adds a line; `Esc` discards; clicking elsewhere places it.
- [ ] **Blur** (`B`): drag over text; it becomes blocks that cannot be read. Annotations over it are not pixelated.
- [ ] **Crop** (`C`): drag the area to keep; the image shrinks and earlier annotations are kept inside it.
- [ ] **Rotate** (`Ctrl+R`): 90° clockwise; four times returns to the original.
- [ ] Color swatches change the color of new shapes, pen strokes and text (the highlighter stays yellow).
- [ ] Undo / redo (`Ctrl+Z`, `Ctrl+Y`, `Ctrl+Shift+Z`, the bottom-bar buttons) step through every change, including crop and rotate; the buttons grey out at the ends.
- [ ] Light and dark theme (`"theme"` in settings.json) both look right: bottom bar, tool ring, swatches.

## Done (acceptance: native resolution)
- [ ] **Copy** (`Enter` or Done › Copy): paste into Paint, Word and a browser chat box; the image is identical to the editor at full resolution. The editor closes; a toast says "Screenshot copied".
- [ ] **Save**: a toast names `HaloDesk 2026-…png` in `Pictures\HaloDesk` (folder created if missing). Open it: same pixel size as the capture, and annotations are sharp at native resolution even if the editor was zoomed out (zoom out with a 4K capture on a small window to check).
- [ ] Save twice within the same second (`Ctrl+S`, `Ctrl+S`): the second file is `… (2).png`; the first is untouched.
- [ ] **Save as**: choose JPEG; the file opens and uses `jpegQuality`. Choosing an existing file asks before replacing it.
- [ ] **Open folder**: Explorer opens the capture folder with the last saved file selected.
- [ ] Set `"captureFolder": "%USERPROFILE%\\Desktop\\Shots"` and save: the next Save goes there. `"captureFolder": "Shots"` (relative) shows a settings error toast and keeps the previous value.
- [ ] Close the editor (X or `Esc`) after annotating without copying or saving: it asks "Discard this screenshot?". After a copy or save it closes without asking.

## Hotkey
- [ ] `"captureHotkey": "Ctrl+Alt+S"` applies on save; `""` turns it off (Settings window lists the active hotkeys).
- [ ] Set it to a hotkey another app owns: a tray notification says it is taken; the ring hotkey keeps working.
- [ ] Pause HaloDesk from the tray: the capture hotkey stops working; resume brings it back.

## Privacy
- [ ] The log (`%LocalAppData%\HaloDesk\logs`) only records capture sizes and scale, never window titles or file contents.
