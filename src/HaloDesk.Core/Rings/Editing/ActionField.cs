namespace HaloDesk.Core.Rings.Editing;

/// <summary>How the ring editor asks for a setting.</summary>
public enum FieldKind
{
    /// <summary>A text of several lines.</summary>
    LongText,

    /// <summary>One of a few values, picked from a list.</summary>
    Choice,

    /// <summary>A whole number in a range, picked from the usual ones.</summary>
    Number,

    /// <summary>A program, picked from the installed apps or with a file dialog.</summary>
    App,

    /// <summary>A file or a folder, picked from the usual ones or with a dialog.</summary>
    FileOrFolder,

    /// <summary>A website address.</summary>
    Website,

    /// <summary>The words after a program, one per line: <c>arg1</c>, <c>arg2</c>, …</summary>
    Lines,
}

/// <summary>A value to pick.</summary>
/// <param name="Value">What <c>rings.json</c> stores; empty means "not set", the action's normal behavior.</param>
/// <param name="Label">What the editor shows.</param>
public sealed record FieldChoice(string Value, string Label)
{
    /// <inheritdoc />
    public override string ToString() => Label; // screen readers read list rows this way
}

/// <summary>One setting of an action, described for people who never saw <c>rings.json</c>.</summary>
/// <param name="Key">Argument name in <c>rings.json</c> (for <see cref="FieldKind.Lines"/> its prefix).</param>
/// <param name="Label">Label.</param>
/// <param name="Kind">How to ask.</param>
/// <param name="Hint">Short help under the box.</param>
public sealed record ActionField(string Key, string Label, FieldKind Kind, string? Hint = null)
{
    /// <summary>Gets the values to pick from.</summary>
    public IReadOnlyList<FieldChoice> Choices { get; init; } = [];

    /// <summary>Gets the name of a list that is only known at run time (<c>presets</c>, <c>languages</c>, <c>apps</c> or <c>queries</c>).</summary>
    public string? ChoiceSource { get; init; }

    /// <summary>Gets the value a newly added slice starts with, so it works at once.</summary>
    public string? Start { get; init; }

    /// <summary>Gets what to do when the setting is missing, or <see langword="null"/> when it may stay empty.</summary>
    public string? Missing { get; init; }

    /// <summary>Gets another setting that makes this one unnecessary.</summary>
    public string? Alternative { get; init; }

    /// <summary>Gets the word after a number, for example <c>minutes</c>.</summary>
    public string Unit { get; init; } = string.Empty;

    /// <summary>Gets a value indicating whether it is picked from a list.</summary>
    public bool IsList => Kind is FieldKind.Choice or FieldKind.Number or FieldKind.App or FieldKind.FileOrFolder;

    /// <summary>Gets the smallest number.</summary>
    public int Min { get; init; }

    /// <summary>Gets the largest number.</summary>
    public int Max { get; init; }
}
