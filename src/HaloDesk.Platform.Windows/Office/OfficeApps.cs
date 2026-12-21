using System.Runtime.InteropServices;
using HaloDesk.Core.Platform;
using Windows.Data.Pdf;
using Windows.Storage;
using Windows.Storage.Streams;

namespace HaloDesk.Platform.Windows.Office;

/// <summary>Uses Microsoft Office when it is installed, else LibreOffice. One file at a time: both are heavy.</summary>
public sealed class OfficeApps : IOfficeApps, IDisposable
{
    private const uint SlideWidth = 1920;

    private readonly string _workRoot;
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Initializes a new instance of the <see cref="OfficeApps"/> class.</summary>
    /// <param name="workRoot">
    /// Folder for temporary files. Must be a real folder: Office runs outside the Store package and cannot see files the
    /// package writes to its private view of <c>%AppData%</c> or <c>%TEMP%</c>.
    /// </param>
    public OfficeApps(string workRoot) => _workRoot = workRoot;

    /// <inheritdoc />
    public string CreateWorkFolder()
    {
        var folder = Path.Combine(_workRoot, Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        return folder;
    }

    /// <inheritdoc />
    public Task ConvertAsync(string source, string output, string format, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentException.ThrowIfNullOrWhiteSpace(format);
        return RunAsync(folder => ConvertCoreAsync(source, output, format, folder, ct), ct);
    }

    /// <inheritdoc />
    public Task ExportSlidesAsync(string source, Action<int, string> save, CancellationToken ct)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);
        ArgumentNullException.ThrowIfNull(save);
        return RunAsync(
            async folder =>
            {
                if (MicrosoftOffice.IsInstalled(OfficeKind.PowerPoint))
                {
                    var count = await MicrosoftOffice.ExportSlidesAsync(source, folder, (int)SlideWidth).ConfigureAwait(false);
                    for (var i = 1; i <= count; i++)
                    {
                        ct.ThrowIfCancellationRequested();
                        save(i, MicrosoftOffice.SlideFile(folder, i));
                    }

                    return;
                }

                // LibreOffice saves only the first slide as a picture, so go through a PDF, which Windows itself can draw.
                var pdf = Path.Combine(folder, "slides.pdf");
                await ConvertCoreAsync(source, pdf, "pdf", folder, ct).ConfigureAwait(false);
                await DrawPagesAsync(pdf, folder, save, ct).ConfigureAwait(false);
            },
            ct);
    }

    /// <inheritdoc />
    public void Dispose() => _gate.Dispose();

    /// <summary>Gets the application a file belongs to.</summary>
    /// <param name="path">File.</param>
    /// <returns>The application.</returns>
    internal static OfficeKind KindOf(string path) => Path.GetExtension(path).ToUpperInvariant() switch
    {
        ".XLSX" or ".XLS" or ".XLSM" or ".ODS" => OfficeKind.Excel,
        ".PPTX" or ".PPT" or ".ODP" => OfficeKind.PowerPoint,
        _ => OfficeKind.Word,
    };

    /// <summary>Draws PDF pages with the PDF support built into Windows.</summary>
    /// <param name="pdf">PDF file.</param>
    /// <param name="folder">Temporary folder.</param>
    /// <param name="save">Gets each page number and its PNG.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A task.</returns>
    internal static async Task DrawPagesAsync(string pdf, string folder, Action<int, string> save, CancellationToken ct)
    {
        var file = await StorageFile.GetFileFromPathAsync(pdf);
        var document = await PdfDocument.LoadFromFileAsync(file);
        for (uint i = 0; i < document.PageCount; i++)
        {
            ct.ThrowIfCancellationRequested();
            using var page = document.GetPage(i);
            using var memory = new InMemoryRandomAccessStream();
            await page.RenderToStreamAsync(memory, new PdfPageRenderOptions { DestinationWidth = SlideWidth });
            var png = MicrosoftOffice.SlideFile(folder, (int)i + 1);
            using (var target = new FileStream(png, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var image = memory.GetInputStreamAt(0).AsStreamForRead())
            {
                await image.CopyToAsync(target, ct).ConfigureAwait(false);
            }

            save((int)i + 1, png);
        }
    }

    private static async Task ConvertCoreAsync(string source, string output, string format, string folder, CancellationToken ct)
    {
        var kind = KindOf(source);
        if (MicrosoftOffice.IsInstalled(kind))
        {
            await MicrosoftOffice.ConvertAsync(kind, source, output, format).ConfigureAwait(false);
            return;
        }

        var soffice = LibreOffice.Find()
            ?? throw new InvalidOperationException($"this conversion needs Microsoft {kind} or the free LibreOffice (libreoffice.org) on this PC");
        await LibreOffice.ConvertAsync(soffice, source, output, format, folder, ct).ConfigureAwait(false);
    }

    private async Task RunAsync(Func<string, Task> work, CancellationToken ct)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        string? folder = null;
        try
        {
            folder = CreateWorkFolder();
            await work(folder).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
        }
        catch (COMException ex)
        {
            throw new InvalidOperationException("Microsoft Office could not convert it: " + ex.Message.Trim(), ex);
        }
        finally
        {
            _gate.Release();
            WorkFolders.Delete(folder);
        }
    }
}
