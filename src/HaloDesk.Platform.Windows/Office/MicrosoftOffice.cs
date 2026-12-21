using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace HaloDesk.Platform.Windows.Office;

/// <summary>
/// Drives the installed Word, Excel and PowerPoint through COM automation, without Office assemblies. Files open read-only,
/// hidden, with macros off and links not updated.
/// </summary>
internal static class MicrosoftOffice
{
    private const int MacrosOff = 3; // msoAutomationSecurityForceDisable
    private const int True = -1; // msoTrue
    private const int False = 0; // msoFalse

    // Makes Office fail on a protected file instead of asking for the password in a hidden window. Ignored without one.
    private const string NoPassword = "-";

    private const string PdfPrinter = "Microsoft Print to PDF";

    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(5);

    /// <summary>Gets whether the application is installed.</summary>
    /// <param name="kind">Application.</param>
    /// <returns><see langword="true"/> if it is.</returns>
    public static bool IsInstalled(OfficeKind kind) => Type.GetTypeFromProgID(ProgId(kind)) is not null;

    /// <summary>Gets the temporary picture of a slide.</summary>
    /// <param name="folder">Temporary folder.</param>
    /// <param name="number">Slide number, from 1.</param>
    /// <returns>The file.</returns>
    public static string SlideFile(string folder, int number) =>
        Path.Combine(folder, string.Create(CultureInfo.InvariantCulture, $"slide-{number}.png"));

    /// <summary>Converts a file.</summary>
    /// <param name="kind">Application.</param>
    /// <param name="source">Source file.</param>
    /// <param name="output">Output file.</param>
    /// <param name="format">Output format.</param>
    /// <returns>A task.</returns>
    public static Task ConvertAsync(OfficeKind kind, string source, string output, string format) => OnStaThreadAsync(() =>
    {
        switch (kind)
        {
            case OfficeKind.Word:
                ConvertWord(source, output, format);
                break;
            case OfficeKind.Excel:
                ConvertExcel(source, output, format);
                break;
            default:
                WithPresentation(source, presentation => presentation.SaveAs(output, 32)); // ppSaveAsPDF
                break;
        }

        return 0;
    });

    /// <summary>Exports every slide as a PNG named by <see cref="SlideFile"/>.</summary>
    /// <param name="source">Presentation.</param>
    /// <param name="folder">Output folder.</param>
    /// <param name="width">Picture width in pixels.</param>
    /// <returns>The number of slides.</returns>
    public static Task<int> ExportSlidesAsync(string source, string folder, int width) => OnStaThreadAsync(() =>
    {
        var count = 0;
        WithPresentation(source, presentation =>
        {
            var height = (int)Math.Round(width * (double)presentation.PageSetup.SlideHeight / (double)presentation.PageSetup.SlideWidth);
            count = (int)presentation.Slides.Count;
            for (var i = 1; i <= count; i++)
            {
                presentation.Slides[i].Export(SlideFile(folder, i), "PNG", width, height);
            }
        });
        return count;
    });

    private static void ConvertWord(string source, string output, string format)
    {
        dynamic app = Create(OfficeKind.Word); // always a new, hidden Word, never the user's
        try
        {
            app.DisplayAlerts = 0;
            app.AutomationSecurity = MacrosOff;
            var document = app.Documents.Open(
                FileName: source, ConfirmConversions: false, ReadOnly: true, AddToRecentFiles: false, PasswordDocument: NoPassword, Visible: false);
            try
            {
                if (format == "pdf")
                {
                    UsePdfPrinterInWord(app);
                    document.ExportAsFixedFormat(output, 17); // wdExportFormatPDF
                }
                else
                {
                    document.SaveAs2(FileName: output, FileFormat: WordFormat(format), AddToRecentFiles: false);
                }
            }
            finally
            {
                document.Close(0); // wdDoNotSaveChanges
            }
        }
        finally
        {
            app.Quit(0);
            Marshal.FinalReleaseComObject(app);
        }
    }

    /// <summary>
    /// Word and Excel lay out pages for the default printer and wait about a minute when it is off or out of reach. The PDF
    /// printer built into Windows always answers. This changes only the hidden application, not the Windows default printer
    /// (Word's own ActivePrinter property would change that).
    /// </summary>
    private static void UsePdfPrinterInWord(dynamic app)
    {
        if (PrinterPort(PdfPrinter) is null)
        {
            return;
        }

        try
        {
            app.WordBasic.FilePrintSetup(Printer: PdfPrinter, DoNotSetAsSysDefault: 1);
        }
        catch (COMException)
        {
            // Only slower: the default printer is used.
        }
    }

    private static void UsePdfPrinterInExcel(dynamic app)
    {
        if (PrinterPort(PdfPrinter) is not { } port)
        {
            return;
        }

        try
        {
            // "Printer on Ne01:", where "on" is in Excel's language: take it from the current value. Needs an open workbook.
            string current = app.ActivePrinter;
            var name = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows NT\CurrentVersion\Windows", "Device", null) is string device ? device.Split(',')[0] : string.Empty;
            var words = name.Length > 0 && current.StartsWith(name, StringComparison.Ordinal) && current.LastIndexOf(' ') > name.Length
                ? current[name.Length..(current.LastIndexOf(' ') + 1)]
                : " on ";
            app.ActivePrinter = PdfPrinter + words + port;
        }
        catch (COMException)
        {
            // Only slower: the default printer is used.
        }
    }

    /// <summary>Gets a printer's port as Office names it (<c>Ne00:</c>), or <see langword="null"/> if it is not installed.</summary>
    private static string? PrinterPort(string printer) =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows NT\CurrentVersion\Devices", printer, null) is string value
        && value.Split(',') is [_, var port, ..] ? port : null;

    private static int WordFormat(string format) => format switch
    {
        "docx" => 16, // wdFormatDocumentDefault
        "doc" => 0, // wdFormatDocument97
        "rtf" => 6, // wdFormatRTF
        "odt" => 23, // wdFormatOpenDocumentText
        _ => throw new InvalidOperationException($"Word cannot save {format}"),
    };

    private static void ConvertExcel(string source, string output, string format)
    {
        dynamic app = Create(OfficeKind.Excel); // always a new, hidden Excel, never the user's
        try
        {
            app.DisplayAlerts = false;
            app.AutomationSecurity = MacrosOff;
            var workbook = app.Workbooks.Open(Filename: source, UpdateLinks: 0, ReadOnly: true, Password: NoPassword, AddToMru: false);
            try
            {
                if (format == "pdf")
                {
                    UsePdfPrinterInExcel(app);
                    workbook.ExportAsFixedFormat(0, output); // xlTypePDF
                }
                else if (format == "xlsx")
                {
                    workbook.SaveAs(output, 51); // xlOpenXMLWorkbook
                }
                else
                {
                    throw new InvalidOperationException($"Excel cannot save {format}");
                }
            }
            finally
            {
                workbook.Close(false);
            }
        }
        finally
        {
            app.Quit();
            Marshal.FinalReleaseComObject(app);
        }
    }

    private static void WithPresentation(string source, Action<dynamic> work)
    {
        if (IsProtected(source))
        {
            throw new InvalidOperationException("it is protected with a password");
        }

        // PowerPoint has one process per user: this may be the one with the user's own presentations open.
        dynamic app = Create(OfficeKind.PowerPoint);
        int security = app.AutomationSecurity;
        try
        {
            app.AutomationSecurity = MacrosOff;
            var presentation = app.Presentations.Open(source, True, False, False); // read-only, titled, without a window
            try
            {
                work(presentation);
            }
            finally
            {
                presentation.Close();
            }
        }
        finally
        {
            app.AutomationSecurity = security;
            if ((int)app.Presentations.Count == 0 && (int)app.Visible == False)
            {
                app.Quit(); // started just for this
            }

            Marshal.FinalReleaseComObject(app);
        }
    }

    /// <summary>A password-protected .pptx is an OLE file instead of a ZIP.</summary>
    private static bool IsProtected(string source)
    {
        if (!Path.GetExtension(source).Equals(".pptx", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        Span<byte> start = stackalloc byte[4];
        using var stream = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return stream.ReadAtLeast(start, 4, throwOnEndOfStream: false) == 4 && start.SequenceEqual<byte>([0xD0, 0xCF, 0x11, 0xE0]);
    }

    private static string ProgId(OfficeKind kind) => kind + ".Application";

    private static dynamic Create(OfficeKind kind) =>
        Activator.CreateInstance(Type.GetTypeFromProgID(ProgId(kind)) ?? throw new InvalidOperationException($"Microsoft {kind} is not installed"))
        ?? throw new InvalidOperationException($"Microsoft {kind} did not start");

    private static async Task<T> OnStaThreadAsync<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                done.SetResult(work());
            }
#pragma warning disable CA1031 // Handed to the caller through the task.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                done.SetException(ex);
            }
        })
        {
            IsBackground = true,
            Name = "Office automation",
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        try
        {
            return await done.Task.WaitAsync(Timeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            throw new InvalidOperationException("Microsoft Office did not answer in time");
        }
        finally
        {
            // Document and workbook objects are released with their wrappers.
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}
