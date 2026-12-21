namespace HaloDesk.Actions.Clipboard.Transforms;

/// <summary>
/// <c>clipboard.sqlInList</c>: turns a column of values (one per line, as copied from a grid or Excel) into a SQL <c>IN</c>
/// list. Numbers stay bare; anything else is quoted with single quotes doubled: <c>'O''Brien'</c>. Blank lines, <c>NULL</c>
/// cells, duplicates and a copied header row are dropped.
/// </summary>
public sealed class SqlInListTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.sqlInList";

    /// <inheritdoc />
    public override string Title => "IN list";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        var values = SqlValues.Parse(input);
        return values.Count == 0
            ? TransformResult.Fail("Copy or select some values, one per line.")
            : TransformResult.Ok($"IN ({SqlValues.List(values)})");
    }
}

/// <summary>
/// <c>clipboard.sqlComment</c>: comments the lines out with <c>-- </c>, or uncomments them if every non-blank line already
/// starts with <c>--</c>.
/// </summary>
public sealed class SqlCommentTransform : TextTransform
{
    /// <inheritdoc />
    public override string Id => "clipboard.sqlComment";

    /// <inheritdoc />
    public override string Title => "Comment";

    /// <inheritdoc />
    public override string Icon => "";

    /// <inheritdoc />
    protected override TransformResult Apply(string input)
    {
        var newline = input.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";
        var lines = input.Split('\n').Select(l => l.TrimEnd('\r')).ToList();
        var content = lines.Where(l => l.Trim().Length > 0).ToList();
        var uncomment = content.Count > 0 && content.All(l => l.TrimStart().StartsWith("--", StringComparison.Ordinal));
        var result = lines.Select(line =>
        {
            if (line.Trim().Length == 0)
            {
                return line;
            }

            if (!uncomment)
            {
                return "-- " + line;
            }

            var at = line.IndexOf("--", StringComparison.Ordinal);
            var rest = line[(at + 2)..];
            return line[..at] + (rest.StartsWith(' ') ? rest[1..] : rest);
        });
        return TransformResult.Ok(string.Join(newline, result));
    }
}
