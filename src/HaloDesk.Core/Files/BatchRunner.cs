namespace HaloDesk.Core.Files;

/// <summary>Progress of a batch.</summary>
/// <param name="Completed">Items finished (successfully or not).</param>
/// <param name="Failed">Items that failed.</param>
/// <param name="Total">All items.</param>
public readonly record struct BatchProgress(int Completed, int Failed, int Total);

/// <summary>The outcome of a batch.</summary>
/// <param name="Outputs">Files produced, in completion order.</param>
/// <param name="Errors">One user-facing message per failed item (file name + reason).</param>
/// <param name="Total">Number of items in the batch.</param>
/// <param name="Cancelled">Whether the user cancelled before every item finished.</param>
public sealed record BatchResult(IReadOnlyList<string> Outputs, IReadOnlyList<string> Errors, int Total, bool Cancelled)
{
    /// <summary>Gets the number of items that produced output.</summary>
    public int Succeeded => Total - Errors.Count - Skipped;

    /// <summary>Gets the number of items not started because of cancellation.</summary>
    public int Skipped { get; init; }
}

/// <summary>Runs per-file work in parallel with a bounded degree of parallelism, collecting failures instead of stopping.</summary>
public static class BatchRunner
{
    /// <summary>Gets the default parallelism: processor count minus one (at least 1), leaving a core for the UI.</summary>
    public static int DefaultParallelism => Math.Max(1, Environment.ProcessorCount - 1);

    /// <summary>Runs <paramref name="work"/> for every item.</summary>
    /// <typeparam name="T">Item type.</typeparam>
    /// <param name="items">Items, typically source file paths.</param>
    /// <param name="work">Converts one item and returns the output paths it produced. Throws to report a failure.</param>
    /// <param name="describe">Names an item in error messages (for example its file name).</param>
    /// <param name="maxParallelism">Maximum concurrent items.</param>
    /// <param name="progress">Receives progress after each item.</param>
    /// <param name="ct">Cancellation: items not yet started are skipped; running items see the token.</param>
    /// <returns>The result. Never throws for item failures or cancellation.</returns>
    public static async Task<BatchResult> RunAsync<T>(
        IReadOnlyList<T> items,
        Func<T, CancellationToken, Task<IReadOnlyList<string>>> work,
        Func<T, string> describe,
        int maxParallelism,
        IProgress<BatchProgress>? progress,
        CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(work);
        ArgumentNullException.ThrowIfNull(describe);

        var outputs = new List<string>();
        var errors = new List<string>();
        var gate = new object();
        var completed = 0;
        var started = 0;

        var options = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, maxParallelism) };
        try
        {
            await Parallel.ForEachAsync(items, options, async (item, _) =>
            {
                // Checked per item so cancelling stops new work but lets running items observe the token themselves.
                if (ct.IsCancellationRequested)
                {
                    return;
                }

                Interlocked.Increment(ref started);
                string? error = null;
                IReadOnlyList<string> produced = [];
                try
                {
                    produced = await work(item, ct).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    error = $"{describe(item)}: cancelled";
                }
#pragma warning disable CA1031 // Each item's failure is collected and reported; the batch continues.
                catch (Exception ex)
#pragma warning restore CA1031
                {
                    error = $"{describe(item)}: {ex.Message}";
                }

                BatchProgress snapshot;
                lock (gate)
                {
                    outputs.AddRange(produced);
                    if (error is not null)
                    {
                        errors.Add(error);
                    }

                    completed++;
                    snapshot = new BatchProgress(completed, errors.Count, items.Count);
                }

                progress?.Report(snapshot);
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Parallel.ForEachAsync itself does not observe ct here, but be defensive.
        }

        return new BatchResult(outputs, errors, items.Count, ct.IsCancellationRequested) { Skipped = items.Count - started };
    }
}
