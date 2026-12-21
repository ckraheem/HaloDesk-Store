# Manual test checklist — Phase 7 (Dev Ring + command actions)

The default rings now include a **Dev** ring, shown when Visual Studio, VS Code, SSMS, Rider, Windows Terminal, PowerShell
or cmd is in front. If you never edited `rings.json` it was upgraded automatically. Before testing, replace the
placeholders in the Dev ring with real values: solution path, repo folder, app pool name and URLs.

## Confirm bubble (acceptance: declining runs nothing)
- [ ] Dev → **git pull**: a bubble appears just below the pointer (above it near the bottom of the screen), on the monitor you are on. It shows `Run "git pull"?` and the exact command `git pull --ff-only` plus `in <folder>`.
- [ ] **Cancel**, `Esc`, and clicking anywhere else each close the bubble, and nothing runs. Check with `git log -1` or the repo's file times: nothing changed. Focus goes back to the app you were in.
- [ ] **Run** (or `Enter`): the command runs.
- [ ] Light and dark theme both look right; the bubble is readable at 100 %, 150 % and 200 % scaling.
- [ ] Tray → **Clear clipboard history** uses the same bubble ("Pinned items are kept.").

## cmd.run
- [ ] git pull in **background** mode: a progress toast "Running git pull" with Cancel appears, then "git pull finished: Already up to date." (or the real last line). With a wrong folder: "The folder … does not exist."
- [ ] Point `workingDirectory` at a folder that is not a repo: "git pull failed (exit code 128): fatal: not a git repository…".
- [ ] A long command (e.g. `"path": "ping", "arg1": "-n", "arg2": "60", "arg3": "127.0.0.1", "mode": "background"`): **Cancel** in the progress toast stops it ("cancelled"); with `"timeout": "5"` it stops after 5 s with a timeout message. Task Manager shows no leftover `ping.exe`.
- [ ] **Window** mode with `"path": "notepad.exe", "arg1": "%TEMP%\\a b & c.txt"`: Notepad offers to create a file named exactly `a b & c.txt`, so the argument arrived as one piece and nothing after `&` ran.
- [ ] `"confirm": "false"` on a cmd.run slice: it runs without the bubble.

## powershell.script
- [ ] Create `%USERPROFILE%\Scripts\deploy.ps1` containing `param($Environment) "Deploying to $Environment"`. Dev → More → **Deploy script**: the bubble shows `Run PowerShell script "deploy.ps1"?` and the full `powershell.exe -NoProfile -NoExit -File …` line. Run: a PowerShell window shows "Deploying to Staging" and stays open.
- [ ] Add `"mode": "background"`: a toast shows "deploy.ps1 finished: Deploying to Staging".
- [ ] `"confirm": "false"` does **not** skip the bubble for scripts.
- [ ] If your execution policy blocks scripts, the window shows PowerShell's own error; `"executionPolicy": "RemoteSigned"` (your choice) lets it run.
- [ ] A `path` that is not `.ps1`, or a missing file: an error toast, nothing runs.

## elevated.run (IIS)
- [ ] With IIS installed and a real pool name, Dev → **Recycle pool**: the bubble shows a shield, "Run "appcmd recycle" as administrator?", the note about UAC, and **Run as administrator**. Then Windows' UAC prompt appears.
- [ ] Accept UAC: the toast "appcmd recycle finished" (exit code 0). A wrong pool name gives "failed (exit code …)".
- [ ] Decline UAC: the toast "Cancelled at the administrator prompt"; HaloDesk keeps running.
- [ ] Cancel the bubble: no UAC prompt appears at all.
- [ ] Task Manager → Details → HaloDesk.exe → "Elevated" column: **No**, before and after.

## file.tail
- [ ] Dev → **Tail log**: today's `%LocalAppData%\HaloDesk\logs\halodesk-YYYYMMDD.log` opens (the newest file), in your default app for .log.
- [ ] Set `"logViewer": "notepad.exe"` (or BareTail, VS Code `code`…): the next Tail log opens in it.
- [ ] A glob that matches nothing, or a folder that does not exist: an error toast naming the folder or pattern.

## sql.copy
- [ ] Dev → More → **Recent orders**: the toast "Query copied"; pasting gives the three-line query.
- [ ] `"path"` pointing to a saved `.sql` file from SSMS (UTF-8 or UTF-16): the query pastes without odd characters.

## Rest of the Dev ring
- [ ] **Open solution**, **Saved queries**, **Copy conn. string**, **Dev site**, **Prod site** do what they say (after you set real paths). Missing paths give an error toast, not a crash.

## Privacy
- [ ] The log records "Action cmd.run finished (success: …)" but never the command's arguments, output, or the query text.
