namespace HaloDesk.Core.Platform;

/// <summary>
/// Conversions that need a real office suite to lay out pages or write its formats: the Microsoft Office on this PC, or
/// LibreOffice when Office is missing. HaloDesk ships neither.
/// </summary>
public interface IOfficeApps
{
    /// <summary>Converts a Word, Excel, PowerPoint or OpenDocument file.</summary>
    /// <param name="source">Source file; opened read-only with macros off.</param>
    /// <param name="output">Output file; an existing file is replaced.</param>
    /// <param name="format">Output format without the dot: <c>pdf</c>, <c>docx</c>, <c>doc</c>, <c>rtf</c>, <c>odt</c> or <c>xlsx</c>.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A task that ends once the output is written.</returns>
    /// <exception cref="InvalidOperationException">No suitable office suite is installed, or it could not convert the file.</exception>
    Task ConvertAsync(string source, string output, string format, CancellationToken ct);

    /// <summary>Draws every slide of a presentation as a PNG into a temporary folder.</summary>
    /// <param name="source">Presentation.</param>
    /// <param name="save">Gets each slide's number (from 1) and its temporary PNG, which is deleted afterwards.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>A task that ends once every slide was handed over.</returns>
    /// <exception cref="InvalidOperationException">No suitable office suite is installed, or it could not convert the file.</exception>
    Task ExportSlidesAsync(string source, Action<int, string> save, CancellationToken ct);

    /// <summary>Creates an empty temporary folder that office suites can also reach. The caller deletes it.</summary>
    /// <returns>The folder.</returns>
    string CreateWorkFolder();
}
