namespace HaloDesk.Core.Notifications;

/// <summary>Shows short, non-activating notifications near the user's work.</summary>
public interface IToastService
{
    /// <summary>Shows a toast. Safe to call from any thread.</summary>
    /// <param name="message">User-facing text. Never include secrets or clipboard contents.</param>
    /// <param name="kind">Visual style.</param>
    void Show(string message, ToastKind kind = ToastKind.Info);

    /// <summary>Shows a progress toast with a Cancel button for a long-running action. Safe to call from any thread.</summary>
    /// <param name="title">What is running, e.g. "Converting to PNG".</param>
    /// <param name="total">Number of items.</param>
    /// <returns>A handle; dispose it (or call <see cref="IProgressToast.Close"/>) when the work ends.</returns>
    IProgressToast StartProgress(string title, int total);
}

/// <summary>A visible progress toast.</summary>
public interface IProgressToast : IDisposable
{
    /// <summary>Gets a token that is cancelled when the user clicks Cancel.</summary>
    CancellationToken Cancellation { get; }

    /// <summary>Updates the progress. Safe to call from any thread.</summary>
    /// <param name="completed">Items finished.</param>
    /// <param name="failed">Items that failed so far.</param>
    void Report(int completed, int failed);

    /// <summary>Hides the toast.</summary>
    void Close();
}

/// <summary>Toast styles.</summary>
public enum ToastKind
{
    /// <summary>Neutral information.</summary>
    Info,

    /// <summary>A completed operation.</summary>
    Success,

    /// <summary>A failure.</summary>
    Error,
}
