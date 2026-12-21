using PdfSharp.Fonts;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace HaloDesk.Actions.FileConvert.Documents;

/// <summary>Opens and saves PDFs with PDFsharp (MIT). Stay on 6.2.x: from 6.5 the package is AGPL.</summary>
internal static class PdfFiles
{
    static PdfFiles() => GlobalFontSettings.UseWindowsFontsUnderWindows = true;

    /// <summary>Opens a PDF. The file itself is read completely and closed again.</summary>
    /// <param name="path">PDF file.</param>
    /// <param name="mode">Import (copy pages from it) or Modify.</param>
    /// <returns>The document.</returns>
    public static PdfDocument Open(string path, PdfDocumentOpenMode mode)
    {
        using var input = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var memory = new MemoryStream();
        input.CopyTo(memory);
        memory.Position = 0;
        try
        {
            var document = PdfReader.Open(memory, mode);
            return document.PageCount > 0 ? document : throw new InvalidOperationException($"{Path.GetFileName(path)} has no pages");
        }
        catch (PdfReaderException ex) when (ex.Message.Contains("password", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"{Path.GetFileName(path)} is protected with a password", ex);
        }
    }

    /// <summary>Creates an empty document ready to be drawn on.</summary>
    /// <returns>The document.</returns>
    public static PdfDocument Create() => new();

    /// <summary>Saves to <paramref name="path"/>, replacing the reserved empty file.</summary>
    /// <param name="document">Document.</param>
    /// <param name="path">Output file.</param>
    public static void Save(PdfDocument document, string path)
    {
        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        document.Save(stream, closeStream: false);
    }
}
