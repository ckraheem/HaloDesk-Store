using HaloDesk.Actions.Clipboard.History;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Rings;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Clipboard;

public sealed class ClipboardHistoryTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("halodesk-clip-").FullName;
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 10, 1, 12, 0, 0, TimeSpan.Zero));
    private readonly ClipboardHistoryStore _store;

    public ClipboardHistoryTests()
    {
        _store = new ClipboardHistoryStore(Path.Combine(_dir, "clipboard.db"), _time);
        _store.Initialize();
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Newest_entries_come_first()
    {
        _store.Add("one");
        _time.Advance(TimeSpan.FromSeconds(1));
        _store.Add("two");

        _store.GetRecent(10).Select(e => e.Text).Should().Equal("two", "one");
    }

    [Fact]
    public void Copying_the_same_text_again_moves_it_to_the_top_without_a_duplicate()
    {
        var first = _store.Add("same");
        _time.Advance(TimeSpan.FromSeconds(1));
        _store.Add("other");
        _time.Advance(TimeSpan.FromSeconds(1));
        var again = _store.Add("same");

        again.Should().Be(first);
        _store.GetRecent(10).Select(e => e.Text).Should().Equal("same", "other");
    }

    [Fact]
    public void Pinned_entries_come_first_and_survive_limits_age_and_clear()
    {
        var pinned = _store.Add("keep me");
        _store.SetPinned(pinned, true);
        for (var i = 0; i < 5; i++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            _store.Add($"item {i}");
        }

        _store.GetRecent(2).Select(e => e.Text).Should().Equal("keep me", "item 4");

        _store.Prune(limit: 2, maxAge: TimeSpan.FromDays(30));
        _store.GetRecent(10).Select(e => e.Text).Should().Equal("keep me", "item 4", "item 3");

        _time.Advance(TimeSpan.FromDays(31));
        _store.Prune(limit: 200, maxAge: TimeSpan.FromDays(30));
        _store.GetRecent(10).Select(e => e.Text).Should().Equal("keep me");

        _store.Add("new");
        _store.Clear();
        _store.GetRecent(10).Select(e => e.Text).Should().Equal("keep me");
    }

    [Fact]
    public void Prune_keeps_at_most_the_limit()
    {
        for (var i = 0; i < 250; i++)
        {
            _time.Advance(TimeSpan.FromMilliseconds(10));
            _store.Add($"entry {i}");
        }

        _store.Prune(limit: 200, maxAge: TimeSpan.FromDays(30));

        _store.Count().Should().Be(200);
        _store.GetRecent(1).Single().Text.Should().Be("entry 249");
    }

    [Fact]
    public void Clear_including_pinned_empties_the_store()
    {
        _store.SetPinned(_store.Add("a"), true);
        _store.Add("b");

        _store.Clear(includePinned: true);

        _store.Count().Should().Be(0);
    }

    [Fact]
    public void Service_records_copies_and_provides_ring_items()
    {
        var monitor = Substitute.For<IClipboardMonitor>();
        using var service = Service(monitor, AppSettings.Default);
        service.Start();

        monitor.TextCopied += Raise.EventWith(new ClipboardTextEventArgs("first line\nsecond line"));

        var item = service.GetItems(ActionContext.Empty, 7).Should().ContainSingle().Subject;
        item.ActionId.Should().Be(PasteHistoryAction.ActionId);
        item.Title.Should().Be("first line\u2026");
        item.Description.Should().Contain("second line");
        service.GetText(long.Parse(item.Args!["id"], System.Globalization.CultureInfo.InvariantCulture)).Should().Be("first line\nsecond line");
    }

    [Fact]
    public void Service_ignores_whitespace_and_respects_history_off()
    {
        var monitor = Substitute.For<IClipboardMonitor>();
        using var service = Service(monitor, AppSettings.Default with { ClipboardHistory = false });
        service.Start();

        monitor.TextCopied += Raise.EventWith(new ClipboardTextEventArgs("secret"));
        monitor.TextCopied += Raise.EventWith(new ClipboardTextEventArgs("   "));

        _store.Count().Should().Be(0);
    }

    [Fact]
    public void Service_applies_the_limit_from_settings()
    {
        var monitor = Substitute.For<IClipboardMonitor>();
        using var service = Service(monitor, AppSettings.Default with { ClipboardHistoryLimit = 3 });
        service.Start();

        for (var i = 0; i < 5; i++)
        {
            _time.Advance(TimeSpan.FromSeconds(1));
            monitor.TextCopied += Raise.EventWith(new ClipboardTextEventArgs($"copy {i}"));
        }

        _store.GetRecent(10).Select(e => e.Text).Should().Equal("copy 4", "copy 3", "copy 2");
    }

    [Fact]
    public void TogglePin_flips_the_entry_and_shows_the_pin_icon()
    {
        var monitor = Substitute.For<IClipboardMonitor>();
        using var service = Service(monitor, AppSettings.Default);
        service.Start();
        monitor.TextCopied += Raise.EventWith(new ClipboardTextEventArgs("pin me"));
        var item = service.GetItems(ActionContext.Empty, 1).Single();

        service.TogglePin(item).Should().BeTrue();
        service.GetItems(ActionContext.Empty, 1).Single().Icon.Should().NotBe(item.Icon);
        service.TogglePin(item).Should().BeFalse();
        service.TogglePin(new RingItem("x", null, "a")).Should().BeNull();
    }

    [Theory]
    [InlineData("short", 20, "short")]
    [InlineData("   \n  padded   line  \n", 20, "padded line")]
    [InlineData("a very long single line of text", 10, "a very lo\u2026")]
    [InlineData("first\nsecond", 20, "first\u2026")]
    public void Preview_is_one_trimmed_line(string text, int max, string expected) =>
        ClipboardHistoryService.Preview(text, max).Should().Be(expected);

    private ClipboardHistoryService Service(IClipboardMonitor monitor, AppSettings settings)
    {
        var config = Substitute.For<IConfigStore>();
        config.Settings.Returns(settings);
        return new ClipboardHistoryService(monitor, _store, config, NullLogger<ClipboardHistoryService>.Instance);
    }
}
