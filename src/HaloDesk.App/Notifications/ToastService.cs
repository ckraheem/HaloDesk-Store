using System.Windows;
using System.Windows.Threading;
using HaloDesk.Core.Config;
using HaloDesk.App.Theming;
using HaloDesk.Core.Geometry;
using HaloDesk.Core.Notifications;
using HaloDesk.Platform.Windows.Windowing;

namespace HaloDesk.App.Notifications;

/// <summary>Shows toasts at the bottom center of the monitor under the cursor. Thread-safe.</summary>
internal sealed class ToastService : IToastService
{
    private const double BottomMarginDips = 48;

    private readonly IForegroundCapture _capture;
    private readonly IConfigStore _config;
    private readonly Dispatcher _dispatcher;
    private ToastWindow? _window;
    private DispatcherTimer? _timer;
    private object? _activeOwner;

    public ToastService(IForegroundCapture capture, IConfigStore config)
    {
        _capture = capture;
        _config = config;
        _dispatcher = Application.Current.Dispatcher;
    }

    /// <inheritdoc />
    public void Show(string message, ToastKind kind = ToastKind.Info)
    {
        if (_dispatcher.CheckAccess())
        {
            ShowCore(message, kind);
        }
        else
        {
            _dispatcher.BeginInvoke(() => ShowCore(message, kind));
        }
    }

    /// <summary>Gets the newest job still running (title, finished count, total), shown in the ring's center while it is open.</summary>
    public (string Title, int Done, int Total)? ActiveJob { get; private set; }

    /// <summary>Raised on the UI thread when <see cref="ActiveJob"/> changes.</summary>
    public event EventHandler? ActiveJobChanged;

    /// <inheritdoc />
    public IProgressToast StartProgress(string title, int total)
    {
        var handle = new ProgressHandle(_dispatcher, title, total, SetActiveJob);
        _dispatcher.BeginInvoke(() => handle.Attach(CreateProgressWindow(title, total, handle)));
        return handle;
    }

    /// <summary>The newest job owns <see cref="ActiveJob"/> until it closes. Runs on the UI thread.</summary>
    private void SetActiveJob(ProgressHandle owner, (string Title, int Done, int Total)? job)
    {
        if (job is null)
        {
            if (!ReferenceEquals(owner, _activeOwner))
            {
                return;
            }

            _activeOwner = null;
        }
        else if (_activeOwner is not null && !ReferenceEquals(owner, _activeOwner) && job.Value.Done > 0)
        {
            return; // An older job still reporting; the newer one keeps the ring.
        }
        else
        {
            _activeOwner = owner;
        }

        ActiveJob = job;
        ActiveJobChanged?.Invoke(this, EventArgs.Empty);
    }

    private ProgressToastWindow CreateProgressWindow(string title, int total, ProgressHandle handle)
    {
        var window = new ProgressToastWindow(title, total, ThemePalette.Resolve(_config.Settings));
        window.CancelRequested += (_, _) =>
        {
            window.MarkCancelling();
            handle.Cancel();
        };

        // Bottom center of the monitor under the cursor, above where result toasts appear.
        var (workArea, dpi) = _capture.GetMonitor(_capture.GetCursorPosition());
        var width = OverlayPlacement.DipsToPixels(window.Width, dpi);
        var height = OverlayPlacement.DipsToPixels(window.Height, dpi);
        var bounds = new Core.Geometry.Rect(
            workArea.Left + ((workArea.Width - width) / 2),
            workArea.Bottom - height - OverlayPlacement.DipsToPixels(BottomMarginDips + 64, dpi),
            width,
            height);
        WindowInterop.SetBounds(window.Handle, bounds);
        window.Show();
        WindowInterop.SetBounds(window.Handle, bounds);
        return window;
    }

    private void ShowCore(string message, ToastKind kind)
    {
        _window ??= new ToastWindow();
        var size = _window.Prepare(message, kind, ThemePalette.Resolve(_config.Settings));

        var (workArea, dpi) = _capture.GetMonitor(_capture.GetCursorPosition());
        var width = OverlayPlacement.DipsToPixels(size.Width, dpi);
        var height = OverlayPlacement.DipsToPixels(size.Height, dpi);
        var bounds = new Core.Geometry.Rect(
            workArea.Left + ((workArea.Width - width) / 2),
            workArea.Bottom - height - OverlayPlacement.DipsToPixels(BottomMarginDips, dpi),
            width,
            height);

        _window.Width = size.Width;
        _window.Height = size.Height;
        WindowInterop.SetBounds(_window.Handle, bounds);
        _window.Show();
        WindowInterop.SetBounds(_window.Handle, bounds); // Re-apply after a possible DPI change on another monitor.

        _timer?.Stop();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(kind == ToastKind.Error ? 5 : 2.5) };
        _timer.Tick += (_, _) =>
        {
            _timer.Stop();
            _window.Hide();
        };
        _timer.Start();
    }

    /// <summary>Thread-safe handle for one progress toast; all window access is marshalled to the UI thread.</summary>
    private sealed class ProgressHandle : IProgressToast
    {
        private readonly Dispatcher _dispatcher;
        private readonly string _title;
        private readonly int _total;
        private readonly Action<ProgressHandle, (string Title, int Done, int Total)?> _onChanged;
        private readonly CancellationTokenSource _cts = new();
        private ProgressToastWindow? _window;
        private (int Completed, int Failed)? _pending;
        private bool _closed;

        public ProgressHandle(Dispatcher dispatcher, string title, int total, Action<ProgressHandle, (string Title, int Done, int Total)?> onChanged)
        {
            _dispatcher = dispatcher;
            _title = title;
            _total = total;
            _onChanged = onChanged;
            _dispatcher.BeginInvoke(() => _onChanged(this, (_title, 0, _total)));
        }

        public CancellationToken Cancellation => _cts.Token;

        public void Attach(ProgressToastWindow window)
        {
            // Runs on the UI thread, possibly after the work already reported progress or finished.
            _window = window;
            if (_closed)
            {
                window.Close();
                return;
            }

            if (_pending is { } p)
            {
                window.Report(p.Completed, p.Failed);
            }
        }

        public void Cancel()
        {
            try
            {
                _cts.Cancel();
            }
            catch (ObjectDisposedException)
            {
                // The work already finished.
            }
        }

        public void Report(int completed, int failed) => _dispatcher.BeginInvoke(() =>
        {
            _pending = (completed, failed);
            _window?.Report(completed, failed);
            if (!_closed)
            {
                _onChanged(this, (_title, completed + failed, _total));
            }
        });

        public void Close() => _dispatcher.BeginInvoke(() =>
        {
            _closed = true;
            _window?.Close();
            _onChanged(this, null);
        });

        public void Dispose()
        {
            Close();
            _dispatcher.BeginInvoke(_cts.Dispose);
        }
    }
}
