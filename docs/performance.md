# Performance report (Phase 10)

Measured on 2026-10-22 on the development PC: Windows 11, two monitors (2560×1600 at 150 % and 1920×1080 at 100 %), NVIDIA
GPU, HaloDesk 0.1.0 Release. The ring was opened by posting `WM_HOTKEY` to HaloDesk's message window, which is the same
path a real key press takes. The script is described at the end.

| Target | Result | Met |
|---|---|---|
| Hotkey to ring visible under 100 ms | First open after start: 25–52 ms. Later opens: 4–12 ms. | Yes |
| Cold start under 1.5 s | Process start to tray and hotkey ready: 0.53–0.65 s (logged "Startup completed": 0.53–0.63 s). | Yes, see note 1 |
| Idle RAM under 120 MB | Memory used once idle (private working set, Task Manager's "Memory" column): 10–16 MB. Committed private bytes: 87 MB before the first ring, 110–137 MB after using the ring. | Yes, see note 2 |

## Notes

1. **First start after installing or rebuilding** took 2.9–8.5 s. During that run Windows Defender scans the 300+ newly
   written files as they load. The next start of the same files takes 0.6 s again. ReadyToRun compilation saved about
   0.1 s on warm starts but made the installer larger, so it is not used.
2. **Memory.** Without trimming, HaloDesk's working set after using the ring was 190–204 MB. Most of that was shared
   images: the NVIDIA driver alone maps about 135 MB. The managed heap is only about 4 MB. After 20 seconds of idle time,
   HaloDesk now compacts the heap and trims its working set to 0–16 MB. The trimmed pages stay on Windows' standby list,
   so the next ring still opened in 6–12 ms. Committed private memory, which is reserved but not resident, is mostly
   WPF's Direct3D pipeline. A test with software rendering lowered it to 61 MB at the same ring latency. It stays on
   hardware rendering so the ring's animations and shadow stay smooth.
3. **Background work while idle:** none. The pointer-following highlight runs only while the ring is open. The update
   check runs once, 30 s after startup, and only for installed copies with a feed set.

## How it was measured

A PowerShell script:

1. Starts `HaloDesk.exe` and waits for the log line "Startup completed in N ms". It records the time from process start.
2. Finds the `HaloDesk.MessageWindow` message-only window of that process.
3. Posts `WM_HOTKEY` (id `0x4D1`, the ring hotkey) to open the ring, then again to close it, six times.
4. Waits 30 s and reads `WorkingSet64` and `PrivateMemorySize64`.
5. Collects the "Ring visible … ms after WM_HOTKEY" lines HaloDesk logs at Information level.

HaloDesk logs these numbers on every run, so you can check them on your own PC in `%LocalAppData%\HaloDesk\logs`.
