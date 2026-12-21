using HaloDesk.Core.Actions;
using HaloDesk.Core.Files;
using HaloDesk.Core.Notifications;
using ImageMagick;
using PdfSharp.Drawing;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>
/// <c>images.toPdf</c>: puts the selected images into one PDF, one image per page in name order, each page the size of its
/// image (photos keep their orientation). Saved as <c>first (combined).pdf</c> next to the first image.
/// </summary>
public sealed class ImagesToPdfAction : IRadialAction
{
    private readonly IToastService _toast;

    /// <summary>Initializes a new instance of the <see cref="ImagesToPdfAction"/> class.</summary>
    /// <param name="toast">Toasts.</param>
    public ImagesToPdfAction(IToastService toast) => _toast = toast;

    /// <inheritdoc />
    public string Id => "images.toPdf";

    /// <inheritdoc />
    public string Title => "Combine into PDF";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => false;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => context is not null && FileTypes.All(context.SelectedFiles, FileTypes.Images);

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        string? output = null;
        try
        {
            ArgumentNullException.ThrowIfNull(context);
            var files = FileTypes.Matching(context.SelectedFiles, FileTypes.Images)
                .OrderBy(Path.GetFileName, StringComparer.CurrentCultureIgnoreCase)
                .ToList();
            if (files.Count == 0)
            {
                return ActionResult.Fail("Select images in Explorer first.");
            }

            using var toast = _toast.StartProgress(Title, files.Count);
            using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, toast.Cancellation);
            output = OutputPaths.Reserve(files[0], ".pdf", "combined");
            var target = output;
            await Task.Run(
                () =>
                {
                    using var pdf = PdfFiles.Create();
                    var streams = new List<MemoryStream>();
                    try
                    {
                        for (var i = 0; i < files.Count; i++)
                        {
                            linked.Token.ThrowIfCancellationRequested();

                            // Magick reads every format (WEBP, HEIC, AVIF, …) and fixes the camera orientation; the PDF gets a JPEG.
                            using var image = new MagickImage(files[i]);
                            image.AutoOrient();
                            image.BackgroundColor = MagickColors.White;
                            image.Alpha(AlphaAction.Remove);
                            image.Quality = 90;
                            var jpeg = new MemoryStream();
                            streams.Add(jpeg);
                            image.Write(jpeg, MagickFormat.Jpeg);
                            jpeg.Position = 0;

                            // 1 pixel at 96 dpi = 0.75 pt.
                            var page = pdf.AddPage();
                            page.Width = XUnit.FromPoint(image.Width * 0.75);
                            page.Height = XUnit.FromPoint(image.Height * 0.75);
                            using var graphics = XGraphics.FromPdfPage(page);
                            using var picture = XImage.FromStream(jpeg);
                            graphics.DrawImage(picture, 0, 0, page.Width.Point, page.Height.Point);
                            toast.Report(i + 1, 0);
                        }

                        PdfFiles.Save(pdf, target);
                    }
                    finally
                    {
                        streams.ForEach(s => s.Dispose());
                    }
                },
                linked.Token).ConfigureAwait(false);

            return new ActionResult(true, $"Combined {files.Count} image(s) into \"{Path.GetFileName(output)}\"", output);
        }
        catch (OperationCanceledException)
        {
            OutputPaths.Release(output);
            return ActionResult.Fail("Combine cancelled.");
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            OutputPaths.Release(output);
            return ActionResult.Fail($"Combine failed: {ex.Message}");
        }
    }
}
