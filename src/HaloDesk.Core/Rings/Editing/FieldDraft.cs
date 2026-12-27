using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using HaloDesk.Core.Actions;

namespace HaloDesk.Core.Rings.Editing;

/// <summary>One setting of the slice being edited. It reads and writes the slice's arguments, so nothing is stored twice.</summary>
public sealed class FieldDraft : INotifyPropertyChanged
{
    private readonly SliceDraft _slice;

    /// <summary>Initializes a new instance of the <see cref="FieldDraft"/> class.</summary>
    /// <param name="slice">The slice.</param>
    /// <param name="field">The setting.</param>
    /// <param name="moreChoices">Values only known at run time.</param>
    public FieldDraft(SliceDraft slice, ActionField field, IEnumerable<FieldChoice>? moreChoices = null)
    {
        ArgumentNullException.ThrowIfNull(slice);
        ArgumentNullException.ThrowIfNull(field);
        (_slice, Field) = (slice, field);
        Choices = [.. field.Choices.Concat(moreChoices ?? [])];
        ListValue();
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Gets the description.</summary>
    public ActionField Field { get; }

    /// <summary>Gets the values to pick from.</summary>
    public ObservableCollection<FieldChoice> Choices { get; }

    /// <summary>Gets the slice it belongs to.</summary>
    public SliceDraft Slice => _slice;

    /// <summary>Gets or sets the value; empty means not set.</summary>
    public string Value
    {
        get => Field.Kind == FieldKind.Lines
            ? string.Join("\r\n", ActionArgs.GetPositional(_slice.ArgMap()))
            : Find(Field.Key)?.Value ?? string.Empty;
        set
        {
            // A list that is being filled or closed reports "nothing chosen"; that is not the user's choice.
            if (value is null && Field.IsList)
            {
                return;
            }

            var text = value ?? string.Empty;
            if (text == Value)
            {
                return;
            }

            var label = Label(Value);
            if (Field.Kind == FieldKind.Lines)
            {
                SetLines(text);
            }
            else
            {
                Store(Field.Key, Field.Kind switch
                {
                    FieldKind.Website => Address(text),
                    FieldKind.Number => text.Trim(),
                    _ => text,
                });
            }

            // The slice is named after what it opens or makes, until the user names it.
            if (Label(Value) is { } name && (_slice.Title.Length == 0 || _slice.Title == label))
            {
                _slice.Title = name;
            }

            // The small second line said something about the old value, such as "50%".
            if (Field.IsList && _slice.ActionId is not "cmd.run")
            {
                _slice.Subtitle = Field.Key == "percent" ? Value + "%" : string.Empty;
            }

            Refresh();
        }
    }

    /// <summary>Gets what is wrong or missing, or <see langword="null"/>.</summary>
    public string? Problem => ActionCatalog.Problem(Field, _slice.ArgMap());

    /// <summary>Tells the editor to read the value again after the arguments changed elsewhere.</summary>
    public void Refresh()
    {
        ListValue();
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Problem)));
    }

    private static string NameOf(string path)
    {
        var name = path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Capital(Path.GetFileNameWithoutExtension(path)) : Path.GetFileName(path);
        return name.Length > 0 ? name.Trim('%') : path;
    }

    private string? Listed(string value) => Choices.FirstOrDefault(c => string.Equals(c.Value, value, StringComparison.OrdinalIgnoreCase))?.Label;

    /// <summary>Keeps the present value in the list: one from a file dialog or a hand-edited file, or "choose" when nothing is set yet.</summary>
    private void ListValue()
    {
        var value = Value;
        if (!Field.IsList || Choices.Any(c => c.Value == value))
        {
            return;
        }

        var label = value.Length == 0 ? "Choose…"
            : Field.Kind is FieldKind.App or FieldKind.FileOrFolder ? NameOf(value.TrimEnd('\\', '/'))
            : Field.Kind == FieldKind.Number && int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? ActionCatalog.NumberLabel(n, Field.Unit)
            : value;
        Choices.Insert(0, new FieldChoice(value, label));
    }

    private static string Address(string text)
    {
        text = text.Trim();
        return text.Length > 0 && !text.Contains(':', StringComparison.Ordinal) && text.Contains('.', StringComparison.Ordinal) ? "https://" + text : text;
    }

    private string? Label(string value)
    {
        value = value.Trim().TrimEnd('\\', '/');
        if (value.Length == 0)
        {
            return null;
        }

        return (Field.Kind, _slice.ActionId) switch
        {
            (FieldKind.App, "launch.app") or (FieldKind.FileOrFolder, "launch.path") => Listed(value) ?? NameOf(value),
            (FieldKind.Website, _) => Uri.TryCreate(value, UriKind.Absolute, out var uri) ? Capital(uri.Host.StartsWith("www.", StringComparison.Ordinal) ? uri.Host[4..] : uri.Host) : null,
            (FieldKind.Choice, "image.convert" or "word.convert" or "excel.convert" or "media.convert") => value.ToUpperInvariant(),
            (FieldKind.LongText, "snippet.paste" or "snippet.copy") => Short(value),
            (FieldKind.Choice, "window.snap") => value == "center" ? "Center" : Capital(value) + " half",
            _ => null,
        };
    }

    /// <summary>The first words of a text, short enough for a slice.</summary>
    private static string Short(string text)
    {
        const int Room = 16;
        var line = text.Split('\r', '\n')[0].Trim();
        if (line.Length <= Room)
        {
            return line;
        }

        var cut = line.LastIndexOf(' ', Room);
        return line[..(cut > 4 ? cut : Room)].TrimEnd(',', '.', ' ') + "…";
    }

    private static string Capital(string text) => text.Length == 0 ? text : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..];

    private ArgDraft? Find(string key) => _slice.Args.LastOrDefault(a => a.Key == key);

    private void Store(string key, string value)
    {
        var arg = Find(key);
        if (value.Length == 0)
        {
            if (arg is not null)
            {
                _slice.Args.Remove(arg);
            }
        }
        else if (arg is null)
        {
            _slice.Args.Add(new ArgDraft(key, value));
        }
        else
        {
            arg.Value = value;
        }
    }

    private void SetLines(string text)
    {
        foreach (var old in _slice.Args.Where(a => a.Key.StartsWith(Field.Key, StringComparison.Ordinal) && int.TryParse(a.Key[Field.Key.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out _)).ToList())
        {
            _slice.Args.Remove(old);
        }

        var n = 0;
        foreach (var line in text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0))
        {
            _slice.Args.Add(new ArgDraft(Field.Key + (++n).ToString(CultureInfo.InvariantCulture), line));
        }
    }
}
