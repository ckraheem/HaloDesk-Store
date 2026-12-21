using System.Globalization;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;

namespace HaloDesk.Actions.FileConvert;

/// <summary>
/// Base for per-file conversions of the Explorer selection: shows a progress toast with Cancel, converts files in parallel
/// (CPU count − 1), writes each output next to its source under a reserved, collision-safe name, and never overwrites a source.
/// </summary>
public abstract class ConversionAction : IRadialAction
{
    private readonly IToastService _toast;

    /// <summary>Initializes a new instance of the <see cref="ConversionAction"/> class.</summary>
    /// <param name="toast">Toasts (progress and results).</param>
    protected ConversionAction(IToastService toast) => _toast = toast;

    /// <inheritdoc />
    public abstract string Id { get; }

    /// <inheritdoc />
    public abstract string Title { get; }

    /// <inheritdoc />
    public abstract string Icon { get; }

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <summary>Gets the extensions this conversion reads.</summary>
    protected abstract IReadOnlySet<string> Accepts { get; }

    /// <summary>Gets the maximum parallel conversions (memory-heavy conversions use less).</summary>
    protected virtual int MaxParallelism => BatchRunner.DefaultParallelism;

    /// <inheritdoc />
    public virtual bool CanExecute(ActionContext context) => context is not null && FileTypes.All(context.SelectedFiles, Accepts);

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        try
        {
            ArgumentNullException.ThrowIfNull(context);
            var files = FileTypes.Matching(context.SelectedFiles, Accepts);
            if (files.Count == 0)
            {
                return ActionResult.Fail($"{Title}: select supported files in Explorer first.");
            }

            var problem = Validate(args, context);
            if (problem is not null)
            {
                return ActionResult.Fail(problem);
            }

            using var toast = _toast.StartProgress(ProgressTitle(args), files.Count);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, toast.Cancellation);
            var progress = new Progress<BatchProgress>(p => toast.Report(p.Completed, p.Failed));

            var result = await BatchRunner.RunAsync(
                files,
                (file, token) => ConvertOneAsync(file, args, token),
                Path.GetFileName,
                MaxParallelism,
                progress,
                linked.Token).ConfigureAwait(false);

            return Summarize(result);
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"{Title} failed: {ex.Message}");
        }
    }

    /// <summary>Checks the arguments before any work starts.</summary>
    /// <param name="args">Slice arguments.</param>
    /// <param name="context">Context.</param>
    /// <returns>A user-facing problem, or <see langword="null"/> if the arguments are fine.</returns>
    protected virtual string? Validate(IReadOnlyDictionary<string, string> args, ActionContext context) => null;

    /// <summary>Gets the progress toast title.</summary>
    /// <param name="args">Slice arguments.</param>
    /// <returns>The title.</returns>
    protected virtual string ProgressTitle(IReadOnlyDictionary<string, string> args) => Title;

    /// <summary>Converts one file. Implementations write through <see cref="WriteOutputAsync"/> (or <see cref="OutputPaths.Reserve"/>) and throw to report a failure.</summary>
    /// <param name="source">Source file.</param>
    /// <param name="args">Slice arguments.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>The files produced.</returns>
    protected abstract Task<IReadOnlyList<string>> ConvertOneAsync(string source, IReadOnlyDictionary<string, string> args, CancellationToken ct);

    /// <summary>
    /// Reserves an output next to <paramref name="source"/>, runs <paramref name="write"/> into it, and deletes it again if
    /// writing fails or is cancelled.
    /// </summary>
    /// <param name="source">Source file.</param>
    /// <param name="extension">Output extension.</param>
    /// <param name="suffix">Name suffix, e.g. <c>converted</c>.</param>
    /// <param name="write">Writes the output file (it may overwrite the reserved empty file).</param>
    /// <returns>The output path.</returns>
    protected static async Task<string> WriteOutputAsync(string source, string extension, string suffix, Func<string, Task> write)
    {
        ArgumentNullException.ThrowIfNull(write);
        var output = OutputPaths.Reserve(source, extension, suffix);
        try
        {
            await write(output).ConfigureAwait(false);
            if (new FileInfo(output).Length == 0)
            {
                throw new InvalidOperationException("the converter produced an empty file");
            }

            return output;
        }
        catch
        {
            OutputPaths.Release(output);
            throw;
        }
    }

    private ActionResult Summarize(BatchResult result)
    {
        var first = result.Outputs.Count > 0 ? result.Outputs[0] : null;
        var files = result.Outputs.Count == 1 ? $"\"{Path.GetFileName(first)}\"" : string.Create(CultureInfo.InvariantCulture, $"{result.Outputs.Count} files");

        if (result.Cancelled)
        {
            return new ActionResult(result.Outputs.Count > 0, $"{Title} cancelled. Created {files}.", first);
        }

        if (result.Errors.Count == 0)
        {
            return new ActionResult(true, $"{Title}: created {files}", first);
        }

        var shown = string.Join("; ", result.Errors.Take(3)) + (result.Errors.Count > 3 ? "; …" : string.Empty);
        return result.Outputs.Count == 0
            ? new ActionResult(false, $"{Title} failed. {shown}")
            : new ActionResult(false, $"{Title}: created {files}, {result.Errors.Count} failed. {shown}", first);
    }
}
