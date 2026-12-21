using System.Globalization;

namespace HaloDesk.Core.Focus;

/// <summary>
/// The optional local log of completed focus sessions (<c>focusLog</c> in settings.json): a CSV file with one row per session.
/// It holds times and lengths only, never window titles or what was worked on.
/// </summary>
public static class FocusLog
{
    /// <summary>The header row.</summary>
    public const string Header = "started,ended,minutes";

    /// <summary>Formats one row: local start and end time (ISO 8601) and the planned length in minutes.</summary>
    /// <param name="session">The completed session.</param>
    /// <returns>The CSV row (no line break).</returns>
    public static string FormatRow(FocusCompletion session)
    {
        ArgumentNullException.ThrowIfNull(session);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"{session.StartedAt.ToLocalTime():yyyy-MM-ddTHH:mm:ssK},{session.EndedAt.ToLocalTime():yyyy-MM-ddTHH:mm:ssK},{session.Planned.TotalMinutes:0.##}");
    }

    /// <summary>Appends a row, creating the file with a header if needed.</summary>
    /// <param name="path">CSV path.</param>
    /// <param name="session">The completed session.</param>
    public static void Append(string path, FocusCompletion session)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var header = File.Exists(path) && new FileInfo(path).Length > 0 ? string.Empty : Header + Environment.NewLine;
        File.AppendAllText(path, header + FormatRow(session) + Environment.NewLine);
    }
}
