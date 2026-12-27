using System.Globalization;
using HaloDesk.Core.Actions;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>An action as the ring editor presents it.</summary>
/// <param name="Id">Action id.</param>
/// <param name="Group">Heading it is listed under.</param>
/// <param name="Description">What it does, in one plain sentence.</param>
/// <param name="Fields">Its settings.</param>
public sealed record ActionInfo(string Id, string Group, string Description, IReadOnlyList<ActionField> Fields)
{
    /// <summary>Gets the name in the editor's list when the action's own title says too little without its ring.</summary>
    public string? Name { get; init; }
}

/// <summary>
/// Plain descriptions of every action and its settings, so the ring editor can offer lists, number boxes and pickers instead of
/// asking for argument names. The actions still check their arguments themselves; this is only what the editor knows.
/// </summary>
public static class ActionCatalog
{
    /// <summary>Heading of actions for developers and database work; listed last.</summary>
    public const string Developers = "For developers";

    private const string Open = "Open";
    private const string Texts = "Texts you use often";
    private const string Screen = "Screenshots and screen";
    private const string Windows = "Windows";
    private const string Focus = "Focus timer";
    private const string Files = "Selected files";
    private const string Pictures = "Pictures";
    private const string Documents = "Documents and PDF";
    private const string Media = "Sound and video";
    private const string Copied = "Copied text";

    private static readonly ActionField Source = Choice("source", "Which text?", ("", "The text I copied last"), ("selection", "The text I selected with the mouse"));

    private static readonly ActionField Output = Choice("output", "What to do with the result?", ("", "Type it where my cursor is"), ("copy", "Only copy it, I paste it myself"), ("view", "Copy it and show it in a window"));

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["launch.app"] = "Start a program",
        ["launch.path"] = "Open a file or folder",
        ["launch.url"] = "Open a website",
        ["snippet.paste"] = "Paste a text",
        ["snippet.copy"] = "Copy a text",
        ["capture.region"] = "Screenshot of a part",
        ["capture.window"] = "Screenshot of a window",
        ["capture.screen"] = "Screenshot of the screen",
        ["window.snap"] = "Move window to a half",
        ["window.maximize"] = "Fill the screen",
        ["files.copyPaths"] = "Copy where files are",
        ["image.stripMetadata"] = "Remove hidden details",
        ["images.toPdf"] = "Pictures into one PDF",
        ["clipboard.plainText"] = "Paste without formatting",
        ["clipboard.trimWhitespace"] = "Remove extra spaces",
        ["clipboard.upper"] = "CAPITAL LETTERS",
        ["clipboard.lower"] = "small letters",
        ["view.content"] = "Show copied text",
        ["focus.pause"] = "Pause or resume focus",
        ["focus.stop"] = "Stop focus",
        ["cmd.run"] = "Run a command",
        ["sql.lookup"] = "Look up in SQL",
        ["clipboard.sqlComment"] = "Comment SQL lines",
        ["clipboard.sqlInList"] = "SQL IN list",
        ["sql.copy"] = "Copy a saved query",
        ["sql.editQuery"] = "Edit a saved query",
    };

    /// <summary>Gets the folders everybody has.</summary>
    private static IReadOnlyList<FieldChoice> Places { get; } =
    [
        .. new[] { "Desktop", "Downloads", "Documents", "Pictures", "Music", "Videos" }.Select(n => new FieldChoice(@"%USERPROFILE%\" + n, n)),
    ];

    /// <summary>Gets the headings in the order the editor lists them.</summary>
    public static IReadOnlyList<string> Groups { get; } = [Open, Texts, Screen, Windows, Files, Pictures, Documents, Media, Copied, Focus, Developers];

    /// <summary>Gets every described action.</summary>
    public static IReadOnlyDictionary<string, ActionInfo> All { get; } = Build().ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);

    /// <summary>Gets an action's description; an unknown action gets an empty one.</summary>
    /// <param name="actionId">Action id.</param>
    /// <returns>The description.</returns>
    public static ActionInfo Find(string actionId) =>
        All.TryGetValue(actionId ?? string.Empty, out var info) ? info : new ActionInfo(actionId ?? string.Empty, Developers, string.Empty, []);

    /// <summary>Gets the settings of a slice that fills itself (clipboard history, presets).</summary>
    public static IReadOnlyList<ActionField> ProviderFields { get; } = [Number("count", "How many slices should it fill?", 1, RingDefinition.MaxItems, string.Empty, null, 1, 2, 3, 4, 5, 6, 7, 8)];

    /// <summary>Gets what still has to be filled in before the action can work, or <see langword="null"/>.</summary>
    /// <param name="actionId">Action id.</param>
    /// <param name="args">Its arguments.</param>
    /// <returns>A sentence for the editor.</returns>
    public static string? Problem(string actionId, IReadOnlyDictionary<string, string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return Find(actionId).Fields.Select(f => Problem(f, args)).FirstOrDefault(p => p is not null);
    }

    /// <summary>Gets what is wrong with one setting, or <see langword="null"/>.</summary>
    /// <param name="field">The setting.</param>
    /// <param name="args">All arguments of the slice.</param>
    /// <returns>A sentence for the editor.</returns>
    public static string? Problem(ActionField field, IReadOnlyDictionary<string, string> args)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(args);
        if (ActionArgs.Get(args, field.Key) is not { } value)
        {
            return field.Missing is not null && (field.Alternative is null || ActionArgs.Get(args, field.Alternative) is null) ? field.Missing : null;
        }

        return field.Kind switch
        {
            FieldKind.Number when !int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n < field.Min || n > field.Max =>
                string.Create(CultureInfo.InvariantCulture, $"{field.Label}: use a number from {field.Min} to {field.Max}."),
            FieldKind.Website when !Uri.TryCreate(value.Trim(), UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") =>
                "Type a website address such as https://example.com.",
            _ => null,
        };
    }

    private static ActionField Choice(string key, string label, params (string Value, string Label)[] choices) =>
        new(key, label, FieldKind.Choice) { Choices = [.. choices.Select(c => new FieldChoice(c.Value, c.Label))] };

    /// <summary>A number picked from a list; <paramref name="unset"/> is what an empty setting means, if it may stay empty.</summary>
    private static ActionField Number(string key, string label, int min, int max, string unit, string? unset, params int[] usual) =>
        new(key, label, FieldKind.Number)
        {
            Min = min,
            Max = max,
            Unit = unit,
            Choices = [.. unset is null ? [] : new[] { new FieldChoice(string.Empty, unset) }, .. usual.Select(n => new FieldChoice(n.ToString(CultureInfo.InvariantCulture), NumberLabel(n, unit)))],
        };

    /// <summary>Writes a number with its unit.</summary>
    /// <param name="number">Number.</param>
    /// <param name="unit">Unit, or empty.</param>
    /// <returns>For example <c>25 minutes</c> or <c>50%</c>.</returns>
    public static string NumberLabel(int number, string unit) => (number, unit) switch
    {
        (0, "minutes") => "No break",
        (_, "%") => string.Create(CultureInfo.InvariantCulture, $"{number}%"),
        (_, "") => number.ToString(CultureInfo.InvariantCulture),
        (_, "seconds") when number >= 60 && number % 60 == 0 => string.Create(CultureInfo.InvariantCulture, $"{number / 60} minute{(number == 60 ? "" : "s")}"),
        _ => string.Create(CultureInfo.InvariantCulture, $"{number} {unit}"),
    };

    private static ActionField App(string label, string missing, params (string Value, string Label)[] more) =>
        new("path", label, FieldKind.App) { Missing = missing, ChoiceSource = "apps", Choices = [.. more.Select(c => new FieldChoice(c.Value, c.Label))] };

    private static IEnumerable<ActionInfo> Build()
    {
        static ActionInfo A(string id, string group, string description, params ActionField[] fields) => new(id, group, description, fields) { Name = Names.GetValueOrDefault(id) };

        yield return A("launch.app", Open, "Starts a program.",
            App("Which program?", "Choose a program from the list."),
            new ActionField(ActionArgs.ArgumentPrefix + "1", "Open a file with it?", FieldKind.FileOrFolder) { Choices = [new FieldChoice(string.Empty, "No, just start it")] });
        yield return A("launch.path", Open, "Opens a file or a folder.",
            new ActionField("path", "Which one?", FieldKind.FileOrFolder) { Missing = "Choose a folder from the list, or press File or Folder.", Choices = Places });
        yield return A("launch.url", Open, "Opens a website in your browser.",
            new ActionField("url", "Website address", FieldKind.Website, "For example https://example.com") { Missing = "Type the website address to open." });

        yield return A("snippet.paste", Texts, "Types a text for you, where the cursor is.",
            new ActionField("text", "Text to paste", FieldKind.LongText) { Missing = "Write the text to paste." });
        yield return A("snippet.copy", Texts, "Copies a text, so you can paste it yourself.",
            new ActionField("text", "Text to copy", FieldKind.LongText) { Missing = "Write the text to copy." });

        yield return A("capture.region", Screen, "Takes a screenshot of the part you mark.");
        yield return A("capture.window", Screen, "Takes a screenshot of the window you are in.");
        yield return A("capture.screen", Screen, "Takes a screenshot of the whole screen.",
            Choice("scope", "Which screen?", ("", "The one my mouse is on"), ("all", "All my screens together")));
        yield return A("capture.text", Screen, "Reads the text in a picture, video or message and copies it.",
            new ActionField("language", "Which language is the text in?", FieldKind.Choice, "Only languages with text recognition installed in Windows are listed.")
            {
                ChoiceSource = "languages",
                Choices = [new FieldChoice("", "The language of my Windows")],
            },
            Choice("output", "What to do with the text?", ("", "Only copy it"), ("view", "Copy it and show it in a window")));
        yield return A("capture.color", Screen, "Copies the color of the point you click.",
            Choice("format", "How to write the color?", ("", "#1E90FF"), ("rgb", "rgb(30, 144, 255)"), ("hsl", "hsl(210, 100%, 56%)")));

        yield return A("window.snap", Windows, "Moves the window you are in to one part of the screen.",
            Choice("position", "Where should the window go?", ("left", "Left half of the screen"), ("right", "Right half of the screen"), ("top", "Top half of the screen"), ("bottom", "Bottom half of the screen"), ("center", "Center of the screen")) with { Start = "left" });
        yield return A("window.maximize", Windows, "Makes the window fill the screen, or puts it back.");
        yield return A("window.nextMonitor", Windows, "Moves the window to your next screen.");
        yield return A("window.topmost", Windows, "Keeps the window above all others, or stops that.");
        yield return A("window.minimizeOthers", Windows, "Hides every other window.");

        yield return A("files.open", Files, "Opens the files you selected.");
        yield return A("files.copyPaths", Files, "Copies where the selected files are stored.",
            Choice("quote", "Put quotes around it?", ("", "No"), ("true", "Yes, for commands and programs")));
        yield return A("files.showInFolder", Files, "Shows the selected files in their folder.");
        yield return A("files.zip", Files, "Packs the selected files into one ZIP file.");

        yield return A("image.convert", Pictures, "Saves the selected pictures in another format.",
            Choice("format", "Save as", ("png", "PNG"), ("jpg", "JPG"), ("webp", "WebP"), ("avif", "AVIF"), ("jxl", "JPEG XL"), ("gif", "GIF"), ("tiff", "TIFF"), ("bmp", "BMP"), ("ico", "ICO (icon)"), ("pdf", "PDF"))
                with { Start = "png", Missing = "Choose a format.", Alternative = "preset" },
            new ActionField("preset", "Or use a preset", FieldKind.Choice, "A preset also sets size and quality. Make your own on the Presets page.")
            {
                ChoiceSource = "presets",
                Choices = [new FieldChoice("", "No preset")],
            });
        yield return A("image.resize", Pictures, "Makes the selected pictures smaller or larger.", Number("percent", "New size", 1, 400, "%", null, 10, 25, 50, 75, 150, 200, 300, 400) with { Start = "50" });
        yield return A("image.grayscale", Pictures, "Makes black and white copies of the selected pictures.");
        yield return A("image.stripMetadata", Pictures, "Removes the place, camera and other hidden details from the selected pictures.");
        yield return A("images.toPdf", Pictures, "Puts all selected pictures into one PDF.");

        yield return A("office.toPdf", Documents, "Turns the selected Word, Excel or PowerPoint files into PDF.");
        yield return A("word.convert", Documents, "Saves the selected Word files in another format.",
            Choice("format", "Save as", ("docx", "Word (DOCX)"), ("txt", "Plain text"), ("html", "Web page (HTML)"), ("md", "Markdown"), ("rtf", "RTF"), ("odt", "OpenDocument (ODT)"), ("doc", "Old Word (DOC)"))
                with { Start = "docx", Missing = "Choose a format." });
        yield return A("excel.convert", Documents, "Saves the selected Excel files in another format.",
            Choice("format", "Save as", ("csv", "CSV, one file per sheet"), ("md", "Markdown table"), ("xlsx", "Excel (XLSX)")) with { Start = "csv", Missing = "Choose a format." });
        yield return A("slides.toImages", Documents, "Saves every slide of a PowerPoint file as a picture.");
        yield return A("pdf.merge", Documents, "Joins the selected PDF files into one.");
        yield return A("pdf.split", Documents, "Saves every page as its own PDF.");
        yield return A("pdf.rotate", Documents, "Turns the pages of the selected PDF files.",
            Choice("degrees", "Which way?", ("90", "To the right"), ("180", "Upside down"), ("270", "To the left")) with { Start = "90" });
        yield return A("pdf.pageNumbers", Documents, "Adds page numbers to the selected PDF files.");
        yield return A("pdf.toText", Documents, "Saves the text of the selected PDF files.");

        yield return A("media.convert", Media, "Converts the selected videos. Needs the free program ffmpeg.",
            Choice("preset", "Save as", ("mp3", "MP3, only the sound"), ("720p", "MP4 video, 720p"), ("gif", "Animated GIF, first 10 seconds")) with { Start = "mp3", Missing = "Choose a format." });

        yield return A("clipboard.plainText", Copied, "Pastes only the words, without fonts, colors and links.", Source, Output);
        yield return A("clipboard.trimWhitespace", Copied, "Removes extra spaces and empty lines.", Source, Output);
        yield return A("clipboard.upper", Copied, "Turns the text into CAPITAL LETTERS.", Source, Output);
        yield return A("clipboard.lower", Copied, "Turns the text into small letters.", Source, Output);
        yield return A("clipboard.titleCase", Copied, "Starts Every Word With A Capital Letter.", Source, Output);
        yield return A("view.content", Copied, "Shows the text in a window, nicely laid out.",
            Source,
            Choice("kind", "How to show it?", ("", "HaloDesk decides"), ("text", "Plain text"), ("markdown", "Markdown"), ("html", "Web page"), ("json", "JSON"), ("xml", "XML")));

        yield return A("focus.start", Focus, "Starts a focus session, followed by a break.",
            Number("minutes", "How long do you want to work?", 1, 180, "minutes", "As set on the General page", 5, 10, 15, 20, 25, 30, 45, 50, 60, 90, 120, 180),
            Number("break", "And the break after it?", 0, 60, "minutes", "As set on the General page", 0, 5, 10, 15, 20, 30, 60));
        yield return A("focus.pause", Focus, "Pauses the focus session, or continues it.");
        yield return A("focus.stop", Focus, "Ends the focus session.");

        yield return A("clipboard.formatJson", Developers, "Lays out JSON so it is easy to read.", Source, Output);
        yield return A("clipboard.minifyJson", Developers, "Puts JSON on one line.", Source, Output);
        yield return A("clipboard.formatSql", Developers, "Lays out SQL so it is easy to read.", Source, Output);
        yield return A("clipboard.sqlInList", Developers, "Turns a column of values into IN (…).", Source, Output);
        yield return A("clipboard.sqlComment", Developers, "Comments SQL lines out, or back in.", Source, Output);
        yield return A("clipboard.jwtDecode", Developers, "Shows what a sign-in token (JWT) contains.", Source, Output with { Start = "view" });
        yield return A("clipboard.base64Encode", Developers, "Encodes the text as Base64.", Source, Output);
        yield return A("clipboard.base64Decode", Developers, "Reads Base64 text.", Source, Output);
        yield return A("clipboard.urlEncode", Developers, "Makes the text safe for a web address.", Source, Output);
        yield return A("clipboard.urlDecode", Developers, "Reads text from a web address.", Source, Output);
        yield return A("clipboard.unixTime", Developers, "Turns a Unix time into a date, and a date into Unix time.", Source, Output);
        yield return A("clipboard.newGuid", Developers, "Creates a new GUID.", Output);
        yield return A("cmd.run", Developers, "Runs a command. It asks first, unless you turn that off.",
            App("Which program?", "Choose a program from the list.", ("dotnet", "dotnet (.NET)"), ("git", "git"), ("npm.cmd", "npm"), ("python", "python"), ("powershell", "PowerShell"), ("cmd", "Command Prompt")),
            new ActionField(ActionArgs.ArgumentPrefix, "What to write after it", FieldKind.Lines, "One word per line, for example build, then -c, then Release."),
            new ActionField("workingDirectory", "In which folder?", FieldKind.FileOrFolder) { Choices = [new FieldChoice(string.Empty, "It does not matter"), new FieldChoice("{project}", "The project of the window I am in"), .. Places] },
            Choice("mode", "What do I see?", ("window", "The command in its own window"), ("background", "Only a message when it is done")) with { Start = "window" },
            Choice("confirm", "Ask me before it runs?", ("", "Yes"), ("false", "No")),
            Number("timeout", "Stop it when it takes too long?", 1, 3600, "seconds", "After 2 minutes", 30, 60, 300, 600, 900, 1800, 3600));
        yield return A("sql.lookup", Developers, "Puts the value you selected into a saved query.",
            new ActionField("queryFile", "Which saved query?", FieldKind.Choice, "The list shows the .sql files in your queries folder.") { Missing = "Choose a saved query, or write one below.", Alternative = "query", ChoiceSource = "queries", Choices = [new FieldChoice(string.Empty, "None, I write it below")] },
            new ActionField("query", "Or the query itself", FieldKind.LongText, "{value} is the selected value, {values} a list of them."),
            Choice("source", "Which value?", ("", "The one I selected"), ("clipboard", "The one I copied last")),
            Choice("newQuery", "Where to put the query?", ("", "In a new query window"), ("false", "Where my cursor is")));
        yield return A("sql.editQuery", Developers, "Opens a saved query to change it.", new ActionField("queryFile", "Which one?", FieldKind.Choice) { ChoiceSource = "queries", Choices = [new FieldChoice(string.Empty, "Show me the folder with all of them")] });
        yield return A("sql.copy", Developers, "Copies a saved query.",
            new ActionField("path", "Which saved query?", FieldKind.FileOrFolder) { Missing = "Press File to choose a .sql file, or write a query below.", Alternative = "text", Choices = [new FieldChoice(string.Empty, "None, I write it below")] },
            new ActionField("text", "Or the query itself", FieldKind.LongText));
    }
}
