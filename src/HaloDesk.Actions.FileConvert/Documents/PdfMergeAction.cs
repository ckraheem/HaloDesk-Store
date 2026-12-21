using HaloDesk.Core.Actions;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;
using PdfSharp.Pdf.IO;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>
/// <c>pdf.merge</c>: merges the selected PDFs (two or more), in file-name order, into <c>first (merged).pdf</c> next to the first one.
/// </summary>
public sealed class PdfMergeAction : IRadialAction
{
    private readonly IToastService _toast;

    /// <summary>Initializes a new instance of the <see cref="PdfMergeAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public PdfMergeAction(IToastService toast) => _toast = toast;

    /// <inheritdoc />
    public string Id => "pdf.merge";

    /// <inheritdoc />
    public string Title => "Merge PDFs";

    /// <inheritdoc />
    public string Icon => "\uE8A9";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) =>
        context is { SelectedFiles.Count: >= 2 } && FileTypes.All(context.SelectedFiles, FileTypes.Pdf);

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        string? output = null;
        try
        {
            ArgumentNullException.ThrowIfNull(context);
            var files = FileTypes.Matching(context.SelectedFiles, FileTypes.Pdf)
                .OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            if (files.Count < 2)
            {
                return ActionResult.Fail("Select two or more PDF files to merge.");
            }

            using var toast = _toast.StartProgress(Title, files.Count);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, toast.Cancellation);
            output = OutputPaths.Reserve(files[0], ".pdf", "merged");
            var target = output;

            await Task.Run(
                () =>
                {
                    using var merged = PdfFiles.Create();
                    for (var i = 0; i < files.Count; i++)
                    {
                        linked.Token.ThrowIfCancellationRequested();
                        using var document = PdfFiles.Open(files[i], PdfDocumentOpenMode.Import);
                        foreach (var page in document.Pages)
                        {
                            merged.AddPage(page);
                        }

                        toast.Report(i + 1, 0);
                    }

                    PdfFiles.Save(merged, target);
                },
                linked.Token).ConfigureAwait(false);

            return new ActionResult(true, $"Merged {files.Count} PDFs into \"{Path.GetFileName(output)}\"", output);
        }
        catch (OperationCanceledException)
        {
            OutputPaths.Release(output);
            return ActionResult.Fail("Merge cancelled.");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            OutputPaths.Release(output);
            return ActionResult.Fail($"Merge failed: {ex.Message}");
        }
    }
}
