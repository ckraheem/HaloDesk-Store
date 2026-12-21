# Manual test checklist — Phase 4 (file conversion)

Select files in Explorer, press the hotkey, and use the **Images**, **Documents** or **Media** ring.
For video, set `"ffmpegPath"` in `settings.json` to your `ffmpeg.exe` (backslashes doubled).

## Images (acceptance)
- [ ] Select **20 mixed images** (PNG, JPG, BMP, GIF, WEBP, HEIC…) → Convert to → PNG. A progress toast ("n of 20", Cancel) appears without taking focus; then "created 20 files". The originals are unchanged (size and modified date), and each output is `name (converted).png` next to its source.
- [ ] Convert the same selection again: outputs are `name (converted 2).png`. Nothing is overwritten.
- [ ] JPG: a transparent PNG becomes JPG with a white (not black) background. Change `"jpegQuality"` to 50 and compare file sizes.
- [ ] WEBP, AVIF, BMP, TIFF: each opens in Photos / a browser.
- [ ] ICO: the file shows a sharp icon at small and large sizes in Explorer (16–256 px).
- [ ] PDF: one page per image.
- [ ] **Half size** halves width and height; **Grayscale** is gray; **Strip metadata** on a phone photo removes the GPS location (File → Properties → Details) and keeps the photo upright.
- [ ] Cancel a large batch (e.g. 100 big photos): it stops quickly; no 0-byte or half-written files remain; the toast says "cancelled".
- [ ] One corrupt file in the selection (rename a .txt to .png): the rest convert; the toast names the failed file.
- [ ] Images with non-ASCII names (`фото.jpg`, `写真.png`) and paths with spaces work.

## Documents
- [ ] Word (.docx, .doc, .rtf), Excel (.xlsx) and PowerPoint (.pptx) → **To PDF**: the PDFs look right (fonts, images, tables) and have no trial watermark.
- [ ] Select two or more PDFs → **Merge PDFs**: `first (merged).pdf` with all pages in file-name order. With one PDF the slice is greyed out.
- [ ] **Split PDF**: one `name (page N).pdf` per page.
- [ ] A password-protected PDF fails with a toast and leaves no partial files.

## Media
- [ ] With `"ffmpegPath": ""`, select an .mp4: the media slices are greyed out (acceptance).
- [ ] With ffmpeg configured: **To MP3** (`name (audio).mp3` plays), **To 720p MP4** (`name (720p).mp4`, never larger than the source), **To GIF** (first 10 s, animated).
- [ ] A 4K or long video: the progress toast stays up; Cancel stops ffmpeg and removes the partial output.

## Privacy
- [ ] While converting Office files or PDFs, HaloDesk makes no network connections (Resource Monitor → Network, or `Get-NetTCPConnection -OwningProcess (Get-Process HaloDesk).Id`).
