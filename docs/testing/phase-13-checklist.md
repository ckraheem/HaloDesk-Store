# Manual test checklist — Phase 13 (presets, watch folders, more formats)

If you never edited `rings.json`, it is upgraded: the Images ring now has **Presets ›** (where **Open** was) and **JXL**
in Convert to (where BMP was). `presets.json` is created with eight presets on first start.

## Presets on the ring
- [ ] Select a large photo (e.g. 4000×3000) → Images ring → **Presets ›**: one slice per preset with a subtitle such as `JPG 82% ≤1920`.
- [ ] **Web JPG**: `photo (Web JPG).jpg` appears next to the photo, 1920 px on the long side, no GPS/camera data (file Properties → Details). The original is unchanged.
- [ ] Run it again: `photo (Web JPG 2).jpg`.
- [ ] **Thumbnail**: a `thumbnails` folder next to the photo holds `photo.jpg` at most 320 px.
- [ ] **Print 300 dpi**: a TIFF whose Properties → Details show 300 dpi.
- [ ] A small image (e.g. 200×100) with Web JPG keeps 200×100 (never enlarged).
- [ ] A PNG logo with transparency and a preset with Background `#FFFFFF`: the transparent area is white.

## Settings → Presets
- [ ] The list shows each preset with its summary; selecting one fills the form.
- [ ] Change **Fit within** to 1600: the summary updates and "Saved" appears; `presets.json` has `"maxWidth": 1600`.
- [ ] Type `abc` in Quality: "Not saved" and a red message; fix it and it saves.
- [ ] Rename a preset to the name of another: red "appears twice" message, nothing saved.
- [ ] **Add**, **Duplicate**, **Remove** and the arrows: the Presets slice follows the new order the next time the ring opens.
- [ ] Format PNG greys out Quality.
- [ ] Edit `presets.json` by hand while the page is open: the page reloads. An invalid hand edit shows a toast with the line and keeps the last good presets.

## Watch folders
- [ ] Settings → Presets → **Add watch folder**, Browse to an empty folder (e.g. `Pictures\Inbox`), preset Web JPG, move originals to `originals`.
- [ ] Copy 3 photos into it: within a few seconds `converted\` holds the three `(Web JPG)` files, `originals\` holds the originals, and one toast says "converted 3 files".
- [ ] Download a large image straight into the folder with a browser: it is converted only after the download finishes.
- [ ] Copying a file into `converted\` or `originals\` does nothing.
- [ ] A non-image file (e.g. `.txt`) is left alone.
- [ ] Exit HaloDesk, copy a photo into the folder, start HaloDesk: it is converted at startup.
- [ ] Clear "move originals to", exit, copy a photo, start: it is **not** converted (only new arrivals are); copy another while running: that one is.
- [ ] **Paused** stops conversions; unticking resumes.
- [ ] A watch folder that does not exist shows a "Watch folder not found" toast and HaloDesk keeps running.
- [ ] Pausing HaloDesk from the tray does not stop watch folders (they are not a hotkey); exiting does.

## More formats
- [ ] Select an iPhone `.heic`, a `.jxl`, an `.svg`, a `.psd` and a `.tga` (one at a time): the **Images** ring opens and **Convert to → PNG** works for each. The PSD comes out as the flattened picture (not one file per layer); the SVG at its own size.
- [ ] **Convert to → JXL** writes a `.jxl` that opens in a viewer with JPEG XL support (e.g. the Windows Photos JPEG XL extension, or a browser).
- [ ] A slice with `"format": "gif"` writes a GIF; an animated WEBP to GIF stays animated.
