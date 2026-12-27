using HaloDesk.Core.Rings;

namespace HaloDesk.Core.Config;

/// <summary>The commented default config files embedded in this assembly.</summary>
public static class DefaultConfig
{
    private static readonly Lazy<RingsDocument> ParsedRings = new(ParseDefaultRings);

    /// <summary>Gets the default <c>rings.json</c> text.</summary>
    public static string RingsJson => ReadResource("rings.json");

    /// <summary>Gets the default <c>settings.json</c> text.</summary>
    public static string SettingsJson => ReadResource("settings.json");

    /// <summary>Gets the default <c>presets.json</c> text.</summary>
    public static string PresetsJson => ReadResource("presets.json");

    /// <summary>Gets the parsed default rings.</summary>
    public static RingsDocument Rings => ParsedRings.Value;

    /// <summary>
    /// Gets the SHA-256 (of the LF-normalized text) of every earlier shipped default <c>rings.json</c>. A user file that matches
    /// one of these was never edited and is upgraded to <see cref="RingsJson"/>.
    /// </summary>
    public static IReadOnlyCollection<string> PreviousRingsSha256 { get; } =
    [
        "74038858bc4c9269ea6ca6a9c4b2d4c0b43ef72433b37ecf5d5cb2e364f348c5", // Phase 2
        "84c92eaae629ddbc452cb2795f82503dc2bc4c3d765b1a94feea1235b4814145", // Phase 3
        "02b8932f3ba42c233748d78739d280f194008457400a955ac0a38a71a8868039", // Phase 4
        "912fbb2c294c3ab45043e8a50eadebb630cd1792d3775bc62760979754c3ae8c", // Phase 5
        "2974574cc875e20b31bb71b18b674d2c3a97f2ea340fc39ccd3ce8bd9880c49f", // Phase 6
        "3a8f6bdfd120e08b3614387487787cf3f3dfd8d3bbb6072339162d3fc2f12a13", // Phases 7-10
        "61885f4f8718f7cf5a52692f3578a45c88a6c7f2a6ced773a2c7d7d41bb80aec", // Phase 11
        "c9b46093605aa9f91daa4b6ce3946c943081506180233f3235f51ffe2c38751f", // Phase 12
        "a053e05da099dd9719df66dfa763572e0c0ed1dcc1104fe9a02cd0823918109b", // Store version 1.0.0
    ];

    /// <summary>Hashes config text the way <see cref="PreviousRingsSha256"/> was computed.</summary>
    /// <param name="text">File contents.</param>
    /// <returns>Lower-case hex SHA-256 of the text with CR characters removed.</returns>
    public static string Sha256(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var bytes = System.Text.Encoding.UTF8.GetBytes(text.Replace("\r", string.Empty, StringComparison.Ordinal));
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    private static RingsDocument ParseDefaultRings() =>
        ConfigParser.ParseRings(RingsJson).Value ?? throw new InvalidOperationException("The built-in rings.json is invalid.");

    private static string ReadResource(string name)
    {
        using var stream = typeof(DefaultConfig).Assembly.GetManifestResourceStream("HaloDesk.Core.Config.Defaults." + name)
            ?? throw new InvalidOperationException($"Missing embedded resource {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
