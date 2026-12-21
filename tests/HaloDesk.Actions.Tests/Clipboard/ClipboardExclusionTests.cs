using HaloDesk.Actions.Clipboard.History;
using HaloDesk.Core.Config;

namespace HaloDesk.Actions.Tests.Clipboard;

public class ClipboardExclusionTests
{
    private static readonly AppSettings Settings = AppSettings.Default with { ClipboardExcludedApps = ["KeePass", "1Password.exe", " Bitwarden "] };

    [Theory]
    [InlineData("KeePass", true)]
    [InlineData("keepass", true)] // any case
    [InlineData("1Password", true)] // ".exe" in the setting is optional
    [InlineData("Bitwarden", true)] // surrounding spaces ignored
    [InlineData("notepad", false)]
    [InlineData("", false)] // unknown owner: recorded as usual
    public void Excluded_apps_are_matched_by_process_name(string owner, bool excluded) =>
        ClipboardHistoryService.IsExcluded(Settings, owner).Should().Be(excluded);

    [Fact]
    public void Nothing_is_excluded_by_default() =>
        ClipboardHistoryService.IsExcluded(AppSettings.Default, "KeePass").Should().BeFalse();
}
