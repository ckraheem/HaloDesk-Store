# Manual test checklist — Phase 11 (Ring 2.0)

The ring is now HaloDesk's own control. Syncfusion's radial menu is gone from both the main ring and the screenshot
editor. If you never edited `rings.json`, it is upgraded: the Window ring has **Maximize** instead of Opacity, the file
rings have **Zip** instead of Show in folder, and the Media ring has subtitles (MP3 · audio only, MP4 · 720p, GIF · animated).

## Look
- [ ] Open the ring. Slices are separate segments with small gaps, there is a faint orbit around the ring, and the slot numbers 1–8 are small near the outer edge. Light and dark both look right; in dark the aimed-at slice has dark text on the light blue.
- [ ] Move around the ring. The slice you aim at fills with the accent color and pops outward. The previous slice settles back smoothly, and the orbit dot glides after the pointer (the short way from 8 to 1).
- [ ] The center shows what the ring acts on when nothing is aimed at:
  - one selected file in Explorer: its name;
  - several JPGs: "3 JPG";
  - mixed files: "3 files"; folders: "2 folders";
  - in VS Code: "Dev";
  - in Notepad (default ring): "Notepad".

  Aim at a slice and the center shows its title and "Press N" (or the slice's hint).
- [ ] Open a submenu. The center shows a back arrow and the submenu's name, and clicking the center goes back. At the top level, clicking the center closes the ring.
- [ ] Opening plays a short zoom and fade, and the slices pop in clockwise. Submenus zoom in, and going back zooms out.
- [ ] Reduce motion on: everything appears at once, and the selection jumps instead of gliding.
- [ ] 100 % and 150 % scaling, and both monitors: the text is sharp and nothing is clipped. A popped slice and the orbit dot stay inside the window.

## Behavior (acceptance: everything works as before)
- [ ] Clicks run slices. Clicking just outside the ring, or anywhere else, closes it. A disabled (faded) slice does nothing.
- [ ] Rest the pointer on a › slice (Snap, Window, Focus, Snippets) for about half a second: it opens without a click. Moving across it quickly does not open it.
- [ ] Arrow keys move the selection, with the dot following, and Enter runs it. 1–8 still work, Backspace goes back, Esc closes.
- [ ] Type to search: the center shows your text and "Enter runs 1", or "No match"; the results are the slices. Esc leaves the search.
- [ ] Clipboard ring: recent items, Shift+number pins, and the center hint says "Shift+N pins".
- [ ] Gesture mode: hold the hotkey (or the middle button), aim far outside the ring, and release. The aimed slice runs. Release over the center and the ring stays open.
- [ ] Focus session running: a green or accent arc around the center, with "Focus · 12:34 left" under the title at the top level.
- [ ] Start a batch conversion (20 images → WEBP) and reopen the ring while it runs. The center shows an accent arc and the job with its count (for example "Convert image · 7 of 20"), which fills up and disappears when done.
- [ ] Hotkey to ring stays fast (log: "Ring visible … ms" well under 100).

## Screenshot editor
- [ ] Right-click in the editor (or press Space). The tool ring is the same style, smaller. The current tool has an accent bar on its inner edge, and the center shows "Tools" and the aimed slice's shortcut.
- [ ] Shapes › and Done › open by click, by resting, or by number. Center or Backspace goes back, Esc closes, and arrow keys plus Enter work.

## New and changed actions
- [ ] Window → **Maximize** maximizes the window you were in, and again restores it. On an app running as administrator, you get the usual "run as admin" message.
- [ ] Select two files and a folder in Explorer → **Zip**. You get `FolderName (zipped).zip` next to them, and the folder keeps its subfolders inside. Doing it again gives `(zipped 2)`, and nothing is overwritten.
- [ ] Settings → Rings → slice details has **Subtitle** and **Hint**. A subtitle shows as a second line on the ring; a hint shows in the center while the slice is aimed at.
