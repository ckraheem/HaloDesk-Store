using HaloDesk.Core.Actions;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>How to use a slice, told step by step with an example.</summary>
/// <param name="When">The situation it helps in.</param>
/// <param name="Steps">What to do, in order.</param>
/// <param name="Before">Example input, or empty.</param>
/// <param name="After">What the example becomes, or empty.</param>
public sealed record ActionGuide(string When, IReadOnlyList<string> Steps, string Before = "", string After = "")
{
    /// <summary>A guide with nothing to say.</summary>
    public static readonly ActionGuide None = new(string.Empty, []);

    private const string NewFile = "The new file appears next to the original, which stays as it is.";

    /// <summary>When to use an action, and an example. What to do is worked out from the kind of action and its settings.</summary>
    private static readonly Dictionary<string, (string When, string Before, string After)> Texts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["clipboard.plainText"] = ("Text from a website or e-mail brings its own font, size and colors into your document. This pastes only the words.", "Meeting at 10:00 (large, blue, underlined)", "Meeting at 10:00 (looks like the rest of your document)"),
        ["clipboard.trimWhitespace"] = ("Text copied from a PDF or a table is full of gaps.", "Meeting    at\t 10:00", "Meeting at 10:00"),
        ["clipboard.upper"] = ("You need a heading or a code in capitals.", "invoice 1042", "INVOICE 1042"),
        ["clipboard.lower"] = ("Someone wrote everything in capitals.", "PLEASE CALL ME", "please call me"),
        ["clipboard.titleCase"] = ("You need names or headings with capital first letters.", "annual sales report", "Annual Sales Report"),
        ["clipboard.formatJson"] = ("JSON arrives on one long line and is hard to read.", "{\"order\":1042,\"paid\":true}", "{\r\n  \"order\": 1042,\r\n  \"paid\": true\r\n}"),
        ["clipboard.minifyJson"] = ("JSON has to fit on one line, for example in a setting.", "{\r\n  \"order\": 1042,\r\n  \"paid\": true\r\n}", "{\"order\":1042,\"paid\":true}"),
        ["clipboard.formatSql"] = ("A query is hard to read on one line.", "select id, name from customers where city = 'Dubai'", "SELECT id,\r\n\tname\r\nFROM customers\r\nWHERE city = 'Dubai'"),
        ["clipboard.sqlInList"] = ("You have a column of numbers and need them in a query.", "101\r\n102\r\n103", "IN (101, 102, 103)"),
        ["clipboard.sqlComment"] = ("You want to switch some lines of a query off for a moment.", "WHERE city = 'Dubai'", "-- WHERE city = 'Dubai'"),
        ["clipboard.jwtDecode"] = ("A sign-in does not work and you want to see who a token is for and when it ends.", "eyJhbGciOi…", "user, rights and end time"),
        ["clipboard.base64Encode"] = ("A program asks for Base64.", "Hello", "SGVsbG8="),
        ["clipboard.base64Decode"] = ("You got Base64 and want to read it.", "SGVsbG8=", "Hello"),
        ["clipboard.urlEncode"] = ("Text with spaces or signs has to go into a link.", "tea & cake", "tea%20%26%20cake"),
        ["clipboard.urlDecode"] = ("A link is full of %20 and you want to read it.", "tea%20%26%20cake", "tea & cake"),
        ["clipboard.unixTime"] = ("A log shows a time as a long number.", "1761645792", "a date and time you can read"),
        ["clipboard.newGuid"] = ("You need an ID that nobody else has.", string.Empty, "3f2b8c1e-5d47-4a90-9c6e-1b7a2f8d0e35"),
        ["view.content"] = ("You copied something long, or something with code in it, and want to read it in peace.", string.Empty, string.Empty),

        ["snippet.paste"] = ("You type the same sentence again and again: a reply, an address, a signature.", string.Empty, string.Empty),
        ["snippet.copy"] = ("You need the same text in several places and want to paste it yourself.", string.Empty, string.Empty),
        ["launch.app"] = ("You start this program often and do not want to look for it.", string.Empty, string.Empty),
        ["launch.path"] = ("You open this file or folder every day.", string.Empty, string.Empty),
        ["launch.url"] = ("You visit this page often: your mail, a time sheet, the news.", string.Empty, string.Empty),

        ["capture.region"] = ("You want to show someone one part of your screen.", string.Empty, string.Empty),
        ["capture.window"] = ("You want a clean picture of one window, without the desktop around it.", string.Empty, string.Empty),
        ["capture.screen"] = ("You want a picture of everything you see.", string.Empty, string.Empty),
        ["capture.text"] = ("The text you need is inside a picture, a video or an error message, so you cannot select it.", "a photo of a phone number", "the number as text"),
        ["capture.color"] = ("You want to use exactly the same color somewhere else.", "a blue logo on your screen", "#1E90FF"),

        ["window.snap"] = ("You want two windows side by side, for example a document and your notes.", string.Empty, string.Empty),
        ["window.maximize"] = ("A window is too small, or you want it back at its old size.", string.Empty, string.Empty),
        ["window.nextMonitor"] = ("You work with two screens and the window is on the wrong one.", string.Empty, string.Empty),
        ["window.topmost"] = ("You want to keep a window in sight while you work in another, for example a video call or a calculator.", string.Empty, string.Empty),
        ["window.minimizeOthers"] = ("Too many windows are open and you want to see only one.", string.Empty, string.Empty),

        ["files.open"] = ("You want to open several files at once.", string.Empty, string.Empty),
        ["files.copyPaths"] = ("Someone asks where a file is, or a program wants its location.", "report.docx", @"C:\Work\report.docx"),
        ["files.showInFolder"] = ("A file is on your desktop and you want to see it in its folder.", string.Empty, string.Empty),
        ["files.zip"] = ("You want to send several files as one.", "photo1.jpg, photo2.jpg", "photo1 (zipped).zip"),
        ["image.convert"] = ("A website or program does not accept your picture's format.", "photo.heic", "photo (converted).png"),
        ["image.resize"] = ("Pictures are too large to send.", "photo.jpg, 4000 × 3000", "photo (half size).jpg, 2000 × 1500"),
        ["image.grayscale"] = ("You want to print without color, or like the look.", "photo.jpg", "photo (grayscale).jpg"),
        ["image.stripMetadata"] = ("Photos can tell where and when you took them. Remove that before you share them.", "photo.jpg with a location", "photo (no metadata).jpg without it"),
        ["images.toPdf"] = ("You took photos of receipts or pages and need one document.", "page1.jpg, page2.jpg", "page1 (combined).pdf"),
        ["office.toPdf"] = ("You want to send a document that looks the same everywhere and cannot be changed by accident.", "offer.docx", "offer.pdf"),
        ["word.convert"] = ("Someone cannot open your Word file, or you need only its text.", "letter.docx", "letter (converted).txt"),
        ["excel.convert"] = ("Another program needs the numbers from your sheet.", "sales.xlsx", "sales (converted).csv"),
        ["slides.toImages"] = ("You want to use slides as pictures, for example in a chat.", "talk.pptx", "talk (slide 1).png, talk (slide 2).png"),
        ["pdf.merge"] = ("You have several PDF files and need to send one.", "offer.pdf, terms.pdf", "offer (merged).pdf"),
        ["pdf.split"] = ("You need only one page of a long PDF.", "contract.pdf with 3 pages", "contract (page 1).pdf, (page 2), (page 3)"),
        ["pdf.rotate"] = ("Scanned pages lie on their side.", "scan.pdf", "scan (rotated).pdf"),
        ["pdf.pageNumbers"] = ("A long PDF has no page numbers.", "report.pdf", "report (numbered).pdf"),
        ["pdf.toText"] = ("You want to reuse the words of a PDF.", "report.pdf", "report (text).txt"),
        ["media.convert"] = ("A video is too large to send, or you need only its sound.", "talk.mp4", "talk (audio).mp3"),

        ["focus.start"] = ("You want to work on one thing without losing track of time.", string.Empty, string.Empty),
        ["focus.pause"] = ("Someone interrupts you during a focus session.", string.Empty, string.Empty),
        ["focus.stop"] = ("You finished early.", string.Empty, string.Empty),

        ["cmd.run"] = ("You type the same command again and again.", string.Empty, string.Empty),
        ["sql.lookup"] = ("You look up the same kind of record many times a day.", "10042", "SELECT … WHERE CustomerId = 10042"),
        ["sql.editQuery"] = ("You want to change the query behind a lookup.", string.Empty, string.Empty),
        ["sql.copy"] = ("You need a longer query often and do not want to look for it.", string.Empty, string.Empty),
    };

    /// <summary>Explains an action with its present settings.</summary>
    /// <param name="actionId">Action id.</param>
    /// <param name="args">Its arguments.</param>
    /// <param name="open">How to reach the slice, for example <c>Press Alt+1 and click "Clean paste".</c></param>
    /// <returns>The guide.</returns>
    public static ActionGuide For(string actionId, IReadOnlyDictionary<string, string> args, string open)
    {
        ArgumentNullException.ThrowIfNull(args);
        return Texts.TryGetValue(actionId ?? string.Empty, out var t) ? new ActionGuide(t.When, [.. Tell(actionId!, args, open)], t.Before, t.After) : None;
    }

    private static string[] Tell(string id, IReadOnlyDictionary<string, string> args, string open)
    {
        string Arg(string key) => ActionArgs.Get(args, key) ?? string.Empty;
        string[] OnFiles(string what, string result = NewFile) => [$"Select {what} in File Explorer.", open, result];

        switch (id)
        {
            case "clipboard.newGuid":
            case var _ when id.StartsWith("clipboard.", StringComparison.Ordinal):
                var selected = Arg("source") == "selection";
                string[] first = id == "clipboard.newGuid" ? ["Click where you want the ID."]
                    : selected ? ["Select the text with the mouse."]
                    : Arg("output").Length == 0 ? ["Copy the text (Ctrl+C).", "Click where you want to have it."]
                    : ["Copy the text (Ctrl+C)."];
                return [.. first, open, Arg("output") switch
                {
                    "copy" => "The result is copied. Paste it where you like (Ctrl+V).",
                    "view" => "The result opens in a window, and is copied too.",
                    _ => selected ? "The selected text changes in place." : "The result is typed there.",
                }];
            case "view.content": return [Arg("source") == "selection" ? "Select the text with the mouse." : "Copy the text (Ctrl+C).", open, "It opens in a window of its own. Esc closes it."];
            case "snippet.paste": return ["Click where the text should go: a mail, a chat, a document.", open, "Your text is typed there."];
            case "snippet.copy": return [open, "Your text is copied. Paste it where you like (Ctrl+V)."];
            case "launch.app": return [open, "The program starts."];
            case "launch.path": return [open, "The file or folder opens."];
            case "launch.url": return [open, "The page opens in your browser."];
            case "capture.region": return [open, "Hold the left mouse button and draw a box around the part you want.", "Mark it up if you like, then copy or save it."];
            case "capture.window": return ["Click the window you want.", open, "Mark the picture up if you like, then copy or save it."];
            case "capture.screen": return [open, "Mark the picture up if you like, then copy or save it."];
            case "capture.text": return ["Make sure you can see the text.", open, "Hold the left mouse button and draw a box around the text.", Arg("output") == "view" ? "The text is copied and shown in a window." : "Paste it where you like (Ctrl+V)."];
            case "capture.color": return [open, "Click the color you want.", "Its code is copied. Paste it where you like (Ctrl+V)."];
            case "window.snap": return ["Click the window you want to move.", open, "It fills that part of the screen. Do the same with a second window for the other half."];
            case "window.maximize": return ["Click the window.", open, "It fills the screen. Do it again to get the old size back."];
            case "window.nextMonitor": return ["Click the window.", open, "It moves to your other screen."];
            case "window.topmost": return ["Click the window.", open, "It stays in front. Do it again to end that."];
            case "window.minimizeOthers": return ["Click the window you want to keep.", open, "All other windows go down to the taskbar."];
            case "files.open": return OnFiles("the files", "They all open.");
            case "files.copyPaths": return OnFiles("one or more files", "Paste the location where you need it (Ctrl+V).");
            case "files.showInFolder": return ["Select the file on your desktop.", open, "Its folder opens with the file marked."];
            case "files.zip": return OnFiles("the files and folders", "One ZIP file with all of them appears next to them.");
            case "images.toPdf": return OnFiles("two or more pictures", "One PDF with all of them appears next to them, in the order of their names.");
            case "pdf.merge": return OnFiles("two or more PDF files", "One PDF appears next to them, in the order of their names.");
            case "office.toPdf": return OnFiles("Word, Excel or PowerPoint files", "A PDF appears next to each. This needs Microsoft Office or the free LibreOffice.");
            case "word.convert": return OnFiles("one or more Word files");
            case "excel.convert": return OnFiles("one or more Excel files");
            case "slides.toImages": return OnFiles("a PowerPoint file", "One picture per slide appears next to it. This needs Microsoft Office or the free LibreOffice.");
            case "media.convert": return OnFiles("one or more videos");
            case var _ when id.StartsWith("pdf.", StringComparison.Ordinal): return OnFiles("one or more PDF files");
            case var _ when id.StartsWith("image.", StringComparison.Ordinal): return OnFiles("one or more pictures");
            case "focus.start": return [open, "Work until the time is up. Open the ring to see how much is left.", "HaloDesk tells you when the break starts and ends."];
            case "focus.pause": return [open, "The clock stops. Do the same again to go on."];
            case "focus.stop": return [open, "The session ends."];
            case "cmd.run": return Arg("confirm") == "false" ? [open, "The command runs."] : [open, "Confirm it.", "The command runs."];
            case "sql.lookup": return [Arg("source") == "clipboard" ? "Copy the value (Ctrl+C)." : "Select the value, for example a customer number.", open, "The query appears with your value in it. Press F5 to run it."];
            case "sql.editQuery": return [open, "Change the query and save it. The lookup uses it at once."];
            case "sql.copy": return [open, "The query is copied. Paste it where you like (Ctrl+V)."];
            default: return [open];
        }
    }
}
