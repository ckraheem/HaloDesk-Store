using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;

namespace HaloDesk.App.Settings;

/// <summary>An icon for a slice.</summary>
/// <param name="Glyph">Character in the icon font.</param>
/// <param name="Name">Name to search for.</param>
internal sealed record SliceIcon(string Glyph, string Name);

/// <summary>Every icon of the Windows icon font, with Microsoft's names (<c>Icons.txt</c>).</summary>
internal static class SliceIcons
{
    /// <summary>The ones that suit most slices, shown first.</summary>
    private const string Usual =
        "E8B7 E8A5 EA90 EB9F E714 E8D6 E722 E896 E898 E80F E774 E715 E8BD E717 E77B E716 E787 E916 E823 E8EF E8C8 E77F E70F E8C6 E74E E74D E749 E72D E721 E713 "
        + "E72E E735 EB51 E8E1 E73E E711 E710 E768 E769 E71A E767 E7F4 E8A7 E76B E76C E70E E70D E740 E8AB E790 E8D2 E8EC E943 E756 E945 E9D2 E719 E7FC E709 E804 E81D E7C1 E82D E753";

    /// <summary>Everyday words for icons Microsoft calls something else.</summary>
    private static readonly Dictionary<string, string> Words = new(StringComparer.OrdinalIgnoreCase)
    {
        ["photo"] = "picture", ["image"] = "picture", ["trash"] = "delete", ["bin"] = "delete", ["internet"] = "globe", ["website"] = "globe", ["web"] = "globe",
        ["email"] = "mail", ["letter"] = "mail", ["time"] = "clock", ["alarm"] = "clock", ["money"] = "payment", ["bank"] = "payment", ["love"] = "heart", ["plane"] = "airplane",
        ["chat"] = "message", ["talk"] = "message", ["gear"] = "settings", ["options"] = "settings", ["user"] = "contact", ["person"] = "contact", ["music"] = "audio", ["game"] = "game",
        ["screen"] = "monitor", ["tick"] = "check", ["ok"] = "accept", ["write"] = "edit", ["pen"] = "edit", ["note"] = "note", ["shopping"] = "shop", ["place"] = "map", ["idea"] = "light",
    };

    private static readonly Lazy<ImmutableArray<SliceIcon>> Loaded = new(Load);

    /// <summary>Gets all icons this PC can draw, the usual ones first.</summary>
    public static ImmutableArray<SliceIcon> All => Loaded.Value;

    /// <summary>Gets how many of <see cref="All"/> are the usual ones.</summary>
    public static int UsualCount { get; private set; }

    /// <summary>Finds icons by name.</summary>
    /// <param name="text">What the user typed.</param>
    /// <returns>Icons whose name has every word, or its everyday meaning.</returns>
    public static IReadOnlyList<SliceIcon> Find(string text)
    {
        var words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return words.Length == 0
            ? All
            : [.. All.Where(i => words.All(w => i.Name.Contains(w, StringComparison.OrdinalIgnoreCase) || (Words.TryGetValue(w, out var other) && i.Name.Contains(other, StringComparison.OrdinalIgnoreCase))))];
    }

    private static ImmutableArray<SliceIcon> Load()
    {
        using var reader = new StreamReader(typeof(SliceIcons).Assembly.GetManifestResourceStream("HaloDesk.App.Settings.Icons.txt")!);
        var icons = new Dictionary<string, SliceIcon>(StringComparer.Ordinal);
        var drawable = Glyphs();
        while (reader.ReadLine() is { } line)
        {
            var code = int.Parse(line.AsSpan(0, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            if (drawable is null || drawable.ContainsKey(code))
            {
                icons.TryAdd(line[..4], new SliceIcon(((char)code).ToString(), line[5..]));
            }
        }

        var usual = Usual.Split(' ').Where(icons.ContainsKey).ToList();
        UsualCount = usual.Count;
        return [.. usual.Select(c => icons[c]), .. icons.Where(i => !usual.Contains(i.Key)).Select(i => i.Value).OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Windows 10 has the older icon font, which lacks some of the icons.</summary>
    private static IDictionary<int, ushort>? Glyphs()
    {
        foreach (var name in new[] { "Segoe Fluent Icons", "Segoe MDL2 Assets" })
        {
            var family = Fonts.SystemFontFamilies.FirstOrDefault(f => f.Source == name);
            if (family is not null && new Typeface(family, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal).TryGetGlyphTypeface(out var face))
            {
                return face.CharacterToGlyphMap;
            }
        }

        return null;
    }
}
