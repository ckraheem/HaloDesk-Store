namespace HaloDesk.Core.Config;

/// <summary>The contents of <c>settings.json</c>.</summary>
public sealed record AppSettings
{
    /// <summary>Gets the global hotkey that opens the context ring, e.g. <c>Alt+1</c>.</summary>
    public string Hotkey { get; init; } = "Alt+1";

    /// <summary>Gets the global hotkey that opens the Clipboard ring. Empty disables it.</summary>
    public string ClipboardHotkey { get; init; } = "Alt+2";

    /// <summary>Gets the global hotkey that starts a region screenshot. Empty disables it.</summary>
    public string CaptureHotkey { get; init; } = "Alt+3";

    /// <summary>Gets the folder screenshots are saved to. Environment variables are expanded; empty means <c>Pictures\HaloDesk</c>.</summary>
    public string CaptureFolder { get; init; } = string.Empty;

    /// <summary>Gets the mouse trigger: <c>Off</c>, or <c>Middle</c> to open the ring by holding the middle button.</summary>
    public string MouseTrigger { get; init; } = MouseTriggers.Off;

    /// <summary>
    /// Gets where Alt+Right-click opens the ring: <c>Off</c> (default), <c>Explorer</c> (Explorer windows and the Desktop: the
    /// ring for the file under the pointer, without the context menu) or <c>Everywhere</c>. Plain right-clicks are never touched.
    /// </summary>
    public string AltRightClick { get; init; } = AltRightClicks.Off;

    /// <summary>
    /// Gets a value indicating whether gesture mode is on: hold the hotkey (or the middle button), move toward a slice and release
    /// to run it. Releasing near the center leaves the ring open.
    /// </summary>
    public bool GestureMode { get; init; }

    /// <summary>Gets a value indicating whether HaloDesk starts when you sign in to Windows (off by default).</summary>
    public bool RunAtLogin { get; init; }

    /// <summary>Gets process names (without <c>.exe</c>) whose clipboard content is never recorded in the history.</summary>
    public IReadOnlyList<string> ClipboardExcludedApps { get; init; } = [];

    /// <summary>Gets a value indicating whether to skip open animations.</summary>
    public bool ReduceMotion { get; init; }

    /// <summary>Gets the theme: <c>System</c>, <c>Light</c> or <c>Dark</c>.</summary>
    public string Theme { get; init; } = "System";

    /// <summary>Gets a value indicating whether clipboard history is recorded.</summary>
    public bool ClipboardHistory { get; init; } = true;

    /// <summary>Gets the most unpinned clipboard items kept.</summary>
    public int ClipboardHistoryLimit { get; init; } = 200;

    /// <summary>Gets how many days unpinned clipboard items are kept.</summary>
    public int ClipboardHistoryDays { get; init; } = 30;

    /// <summary>Gets the quality (1–100) for JPG, WEBP and AVIF output.</summary>
    public int JpegQuality { get; init; } = 90;

    /// <summary>Gets the path to <c>ffmpeg.exe</c> (or its folder). Empty disables the media conversions.</summary>
    public string FfmpegPath { get; init; } = string.Empty;

    /// <summary>Gets the length of a focus session in minutes (1–180).</summary>
    public int FocusMinutes { get; init; } = 25;

    /// <summary>Gets the length of the break that follows a focus session in minutes (0 = no break, up to 60).</summary>
    public int BreakMinutes { get; init; } = 5;

    /// <summary>Gets a value indicating whether completed focus sessions are logged to a local CSV file.</summary>
    public bool FocusLog { get; init; }

    /// <summary>
    /// Gets the folder the Dev ring's commands run in: <c>{project}</c> in a <c>cmd.run</c> slice is replaced by it (your repository
    /// or solution folder). Environment variables are expanded.
    /// </summary>
    public string ProjectFolder { get; init; } = string.Empty;

    /// <summary>
    /// Gets the folders that hold your repositories (for example <c>F:\source</c>). When the ring opens over VS Code or Rider,
    /// the folder or solution name in the window title is looked up here (two levels down). Visual Studio is asked for its
    /// solution directly. <c>%USERPROFILE%\source\repos</c>, <c>%USERPROFILE%\source</c> and the folder above
    /// <see cref="ProjectFolder"/> are always searched too.
    /// </summary>
    public IReadOnlyList<string> ProjectRoots { get; init; } = [];

    /// <summary>Gets the old <c>file.tail</c> viewer. No longer used; kept so older settings files still load.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public string LogViewer { get; init; } = string.Empty;

    /// <summary>
    /// Gets the OpenAI-compatible chat endpoint for Ask AI, e.g. <c>https://api.example.com/v1</c> (<c>/chat/completions</c> is
    /// added when missing). Empty turns Ask AI off. The API key is not stored here: it is kept with Windows DPAPI.
    /// </summary>
    public string AiEndpoint { get; init; } = string.Empty;

    /// <summary>Gets the model name sent to <see cref="AiEndpoint"/>.</summary>
    public string AiModel { get; init; } = string.Empty;

    /// <summary>
    /// Gets the endpoint the user agreed to send code to (in the confirm bubble). Ask AI asks again whenever
    /// <see cref="AiEndpoint"/> changes.
    /// </summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public string AiAcceptedEndpoint { get; init; } = string.Empty;

    /// <summary>Gets the built-in defaults.</summary>
    public static AppSettings Default { get; } = new();

    /// <summary>
    /// Compares by value, including the contents of <see cref="ClipboardExcludedApps"/> (a record would compare the list by
    /// reference): two settings are equal when they would be saved the same.
    /// </summary>
    /// <param name="other">Other settings.</param>
    /// <returns><see langword="true"/> if equal.</returns>
    public bool Equals(AppSettings? other) =>
        other is not null && (ReferenceEquals(this, other) || string.Equals(ConfigParser.Serialize(this), ConfigParser.Serialize(other), StringComparison.Ordinal));

    /// <inheritdoc />
    public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(ConfigParser.Serialize(this));
}

/// <summary>Values of <see cref="AppSettings.MouseTrigger"/>.</summary>
public static class MouseTriggers
{
    /// <summary>No mouse trigger.</summary>
    public const string Off = "Off";

    /// <summary>Hold the middle button (a quick middle click still reaches the app).</summary>
    public const string Middle = "Middle";
}

/// <summary>Values of <see cref="AppSettings.AltRightClick"/>.</summary>
public static class AltRightClicks
{
    /// <summary>Alt+Right-click reaches the app.</summary>
    public const string Off = "Off";

    /// <summary>Over Explorer and the Desktop.</summary>
    public const string Explorer = "Explorer";

    /// <summary>Over any window.</summary>
    public const string Everywhere = "Everywhere";

    /// <summary>Converts the setting to the trigger's mode.</summary>
    /// <param name="value">Setting value.</param>
    /// <returns>The mode; anything unknown is off.</returns>
    public static Platform.AltRightClickMode Parse(string? value) => value switch
    {
        Explorer => Platform.AltRightClickMode.Explorer,
        Everywhere => Platform.AltRightClickMode.Everywhere,
        _ => Platform.AltRightClickMode.Off,
    };
}
