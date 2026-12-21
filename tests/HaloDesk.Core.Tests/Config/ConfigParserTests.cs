using HaloDesk.Core.Config;
using HaloDesk.Core.Rings;

namespace HaloDesk.Core.Tests.Config;

public class ConfigParserTests
{
    private const string MinimalRings = """
        {
          "rings": [
            { "name": "default", "items": [ { "actionId": "snippet.copy", "args": { "text": "hi" } } ] }
          ]
        }
        """;

    [Fact]
    public void Built_in_default_rings_are_valid()
    {
        var result = ConfigParser.ParseRings(DefaultConfig.RingsJson);

        result.Errors.Should().BeEmpty();
        result.Value!.Rings.Select(r => r.Name).Should().Contain(["default", "Images", "Browser"]);
    }

    [Fact]
    public void Saved_settings_keep_hotkeys_readable_and_round_trip()
    {
        var settings = new AppSettings { Hotkey = "Ctrl+Shift+H", CaptureFolder = @"D:\Shots & more" };

        var json = ConfigParser.Serialize(settings);

        json.Should().Contain("\"hotkey\": \"Ctrl+Shift+H\"").And.NotContain("\\u002B").And.Contain("Shots & more");
        ConfigParser.ParseSettings(json).Value.Should().Be(settings);
    }

    [Fact]
    public void Two_features_cannot_share_a_hotkey()
    {
        var settings = new AppSettings { Hotkey = "Ctrl+Alt+H", ClipboardHotkey = "ctrl+alt+h" };

        ConfigParser.ValidateSettings(settings).Should().ContainSingle()
            .Which.Message.Should().Contain("clipboardHotkey").And.Contain("already opens the ring");
        ConfigParser.ValidateSettings(settings with { ClipboardHotkey = "" }).Should().BeEmpty();
    }

    [Fact]
    public void Built_in_default_settings_are_valid()
    {
        var result = ConfigParser.ParseSettings(DefaultConfig.SettingsJson);

        result.Errors.Should().BeEmpty();
        result.Value.Should().Be(AppSettings.Default);
    }

    [Fact]
    public void Parses_comments_trailing_commas_and_nested_rings()
    {
        const string json = """
            // comment
            {
              "rings": [
                {
                  "name": "default",
                  /* block comment */
                  "items": [
                    { "title": "More", "items": [ { "actionId": "launch.url", "args": { "url": "https://x" } }, ] },
                  ],
                },
              ],
            }
            """;

        var result = ConfigParser.ParseRings(json);

        result.IsSuccess.Should().BeTrue();
        var more = result.Value!.Default.Items[0];
        more.IsSubmenu.Should().BeTrue();
        more.Items![0].Args!["url"].Should().Be("https://x");
    }

    [Fact]
    public void Property_names_are_case_insensitive()
    {
        var result = ConfigParser.ParseRings("""{ "Rings": [ { "Name": "default", "Items": [ { "ActionID": "a" } ] } ] }""");

        result.IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Invalid_json_reports_line_and_column()
    {
        const string json = "{\n  \"rings\": [\n    { \"name\": \"default\" \"items\": [] }\n  ]\n}";

        var result = ConfigParser.ParseRings(json);

        result.IsSuccess.Should().BeFalse();
        var error = result.Errors.Should().ContainSingle().Subject;
        error.File.Should().Be("rings.json");
        error.Line.Should().Be(3);
        error.Column.Should().BeGreaterThan(0);
        error.ToString().Should().StartWith("rings.json line 3, column");
    }

    [Fact]
    public void Unknown_property_is_reported_so_typos_do_not_silently_disappear()
    {
        var result = ConfigParser.ParseRings("""{ "rings": [ { "name": "default", "itmes": [] } ] }""");

        result.IsSuccess.Should().BeFalse();
        result.Errors[0].Message.Should().Contain("itmes");
    }

    [Fact]
    public void More_than_eight_slices_is_an_error()
    {
        var items = string.Join(",", Enumerable.Range(0, 9).Select(_ => """{ "actionId": "a" }"""));
        var result = ConfigParser.ParseRings($$"""{ "rings": [ { "name": "default", "items": [ {{items}} ] } ] }""");

        result.Errors.Should().ContainSingle(e => e.Message.Contains("9 items"));
    }

    [Fact]
    public void Missing_default_ring_is_an_error()
    {
        var result = ConfigParser.ParseRings("""{ "rings": [ { "name": "Web", "match": { "processes": ["chrome"] }, "items": [ { "actionId": "a" } ] } ] }""");

        result.Errors.Should().ContainSingle(e => e.Message.Contains("\"default\""));
    }

    [Theory]
    [InlineData("""{ "title": "x" }""")] // neither actionId nor items
    [InlineData("""{ "actionId": "a", "items": [ { "actionId": "b" } ] }""")] // both
    public void Item_needs_exactly_one_of_actionId_or_items(string item)
    {
        var result = ConfigParser.ParseRings($$"""{ "rings": [ { "name": "default", "items": [ {{item}} ] } ] }""");

        result.Errors.Should().ContainSingle(e => e.Message.Contains("exactly one"));
    }

    [Fact]
    public void Non_default_ring_without_match_is_an_error()
    {
        var result = ConfigParser.ParseRings("""
            { "rings": [
              { "name": "default", "items": [ { "actionId": "a" } ] },
              { "name": "Orphan", "items": [ { "actionId": "a" } ] }
            ] }
            """);

        result.Errors.Should().ContainSingle(e => e.Message.Contains("Orphan") && e.Message.Contains("match"));
    }

    [Fact]
    public void Duplicate_ring_names_are_an_error()
    {
        var result = ConfigParser.ParseRings("""
            { "rings": [
              { "name": "default", "items": [ { "actionId": "a" } ] },
              { "name": "DEFAULT", "items": [ { "actionId": "a" } ] }
            ] }
            """);

        result.Errors.Should().Contain(e => e.Message.Contains("more than once"));
    }

    [Fact]
    public void Nesting_deeper_than_three_levels_is_an_error()
    {
        const string leaf = """{ "actionId": "a" }""";
        var level3 = $$"""{ "title": "L3", "items": [ { "title": "L4", "items": [ {{leaf}} ] } ] }""";
        var level2 = $$"""{ "title": "L2", "items": [ {{level3}} ] }""";

        var result = ConfigParser.ParseRings($$"""{ "rings": [ { "name": "default", "items": [ {{level2}} ] } ] }""");

        result.Errors.Should().ContainSingle(e => e.Message.Contains("nests too deep"));
    }

    [Fact]
    public void Built_in_clipboard_ring_has_seven_history_slots_and_a_transform_submenu()
    {
        var clipboard = ConfigParser.ParseRings(DefaultConfig.RingsJson).Value!.Find("clipboard")!;

        clipboard.Match.Should().BeNull();
        clipboard.Items[0].Provider.Should().Be("clipboard.history");
        ConfigParser.ProviderSlots(clipboard.Items[0]).Should().Be(7);
        clipboard.Items[1].IsSubmenu.Should().BeTrue();
    }

    [Fact]
    public void Provider_slots_count_towards_the_eight_slice_limit()
    {
        var result = ConfigParser.ParseRings("""
            { "rings": [ { "name": "default", "items": [
              { "provider": "clipboard.history", "args": { "count": "7" } },
              { "actionId": "a" },
              { "actionId": "b" }
            ] } ] }
            """);

        result.Errors.Should().ContainSingle(e => e.Message.Contains("9 items"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("9")]
    [InlineData("seven")]
    public void Provider_count_must_be_one_to_eight(string count)
    {
        var result = ConfigParser.ParseRings($$"""{ "rings": [ { "name": "default", "items": [ { "provider": "p", "args": { "count": "{{count}}" } } ] } ] }""");

        result.Errors.Should().Contain(e => e.Message.Contains("\"count\""));
    }

    [Fact]
    public void Provider_cannot_be_combined_with_actionId()
    {
        var result = ConfigParser.ParseRings("""{ "rings": [ { "name": "default", "items": [ { "provider": "p", "actionId": "a" } ] } ] }""");

        result.Errors.Should().ContainSingle(e => e.Message.Contains("exactly one"));
    }

    [Fact]
    public void Settings_validate_clipboard_values()
    {
        ConfigParser.ParseSettings("""{ "clipboardHotkey": "" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "clipboardHotkey": "V" }""").Errors.Should().Contain(e => e.Message.Contains("clipboardHotkey"));
        ConfigParser.ParseSettings("""{ "clipboardHistoryLimit": 0 }""").Errors.Should().Contain(e => e.Message.Contains("clipboardHistoryLimit"));
        ConfigParser.ParseSettings("""{ "clipboardHistoryDays": 0 }""").Errors.Should().Contain(e => e.Message.Contains("clipboardHistoryDays"));
    }

    [Fact]
    public void Settings_validate_capture_values()
    {
        ConfigParser.ParseSettings("""{ "captureHotkey": "" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "captureHotkey": "Win+Shift+PrintScreen" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "captureHotkey": "PrintScreen" }""").Errors.Should().Contain(e => e.Message.Contains("captureHotkey"));

        ConfigParser.ParseSettings("""{ "captureFolder": "" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "captureFolder": "D:\\Shots" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "captureFolder": "%USERPROFILE%\\Pictures\\Screenshots" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "captureFolder": "Screenshots" }""").Errors.Should().Contain(e => e.Message.Contains("captureFolder"));
    }

    [Fact]
    public void Settings_validate_mouse_trigger_and_exclusions()
    {
        ConfigParser.ParseSettings("""{ "mouseTrigger": "Middle", "gestureMode": true, "runAtLogin": true, "clipboardExcludedApps": [ "KeePass" ] }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "mouseTrigger": "Right" }""").Errors.Should().Contain(e => e.Message.Contains("mouseTrigger"));
        ConfigParser.ParseSettings("""{ "altRightClick": "Explorer", "projectFolder": "C:\\repos\\App" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "altRightClick": "Always" }""").Errors.Should().Contain(e => e.Message.Contains("altRightClick"));
        ConfigParser.ParseSettings("""{ "projectFolder": "repos" }""").Errors.Should().Contain(e => e.Message.Contains("projectFolder"));
        ConfigParser.ParseSettings("""{ "logViewer": "notepad.exe" }""").IsSuccess.Should().BeTrue(); // retired setting still loads
        AltRightClicks.Parse("Explorer").Should().Be(HaloDesk.Core.Platform.AltRightClickMode.Explorer);
        AltRightClicks.Parse("nonsense").Should().Be(HaloDesk.Core.Platform.AltRightClickMode.Off);
        ConfigParser.ParseSettings("""{ "clipboardExcludedApps": [ "" ] }""").Errors.Should().Contain(e => e.Message.Contains("clipboardExcludedApps"));

        var defaults = ConfigParser.ParseSettings(DefaultConfig.SettingsJson).Value!;
        defaults.MouseTrigger.Should().Be(MouseTriggers.Off);
        defaults.GestureMode.Should().BeFalse();
        defaults.RunAtLogin.Should().BeFalse(); // off by default (AGENTS.md §6)
        defaults.ClipboardExcludedApps.Should().BeEmpty();
    }

    [Fact]
    public void Settings_validate_focus_lengths()
    {
        ConfigParser.ParseSettings("""{ "focusMinutes": 50, "breakMinutes": 0, "focusLog": true }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "focusMinutes": 0 }""").Errors.Should().Contain(e => e.Message.Contains("focusMinutes"));
        ConfigParser.ParseSettings("""{ "focusMinutes": 181 }""").Errors.Should().Contain(e => e.Message.Contains("focusMinutes"));
        ConfigParser.ParseSettings("""{ "breakMinutes": -1 }""").Errors.Should().Contain(e => e.Message.Contains("breakMinutes"));
        ConfigParser.ParseSettings("""{ "breakMinutes": 61 }""").Errors.Should().Contain(e => e.Message.Contains("breakMinutes"));
    }

    [Fact]
    public void Default_ring_has_window_and_focus_submenus()
    {
        var items = DefaultConfig.Rings.Default.Items;
        var window = items.Single(i => i.Title == "Window");
        var focus = items.Single(i => i.Title == "Focus");

        static IEnumerable<string?> Ids(RingItem item) => (item.Items ?? []).SelectMany(i => i.Items is null ? [i.ActionId] : Ids(i));
        Ids(window).Should().Contain(["window.snap", "window.nextMonitor", "window.topmost", "window.maximize", "window.minimizeOthers"]);
        Ids(focus).Should().Contain(["focus.start", "focus.pause", "focus.stop"]);
        items.Should().HaveCount(8);
    }

    [Fact]
    public void Default_dev_and_sql_rings_open_in_their_tools_and_run_in_the_project_folder()
    {
        var rings = DefaultConfig.Rings;
        var dev = rings.Find("Dev")!;
        var sql = rings.Find("SQL")!;

        new RingResolver().Resolve(rings, "devenv", []).Should().BeSameAs(dev);
        new RingResolver().Resolve(rings, "Code", []).Should().BeSameAs(dev);
        new RingResolver().Resolve(rings, "Ssms", []).Should().BeSameAs(sql);
        new RingResolver().Resolve(rings, "notepad", []).Name.Should().Be("default");

        static IEnumerable<RingItem> Flatten(IEnumerable<RingItem> items) => items.SelectMany(i => i.Items is null ? [i] : Flatten(i.Items));
        var slices = Flatten(dev.Items).ToList();
        var commands = slices.Where(i => i.ActionId == "cmd.run").ToList();

        // Commands are cmd.run only: a program plus separate arguments (never a command line), always in the project folder.
        // The only other slices are Ask AI's, which ask before sending anything.
        slices.Except(commands).Select(i => i.ActionId).Should().OnlyContain(id => id == "ai.ask").And.NotBeEmpty();
        commands.Should().OnlyContain(i => !i.Args!["path"].Contains(' ', StringComparison.Ordinal) && i.Args["workingDirectory"] == "{project}");
        commands.Select(i => string.Join(' ', i.Args!.Where(a => a.Key.StartsWith("arg", StringComparison.Ordinal)).Select(a => a.Value)))
            .Should().Contain(["build", "run", "test", "restore", "pull --ff-only", "fetch --all --prune"]);

        // The SQL ring edits the selection, pastes or views queries, or asks AI (after confirming); nothing in it runs SQL.
        Flatten(sql.Items).Select(i => i.ActionId).Should().OnlyContain(id => id!.StartsWith("clipboard.", StringComparison.Ordinal)
            || id == "snippet.paste" || id == "launch.path" || id == "sql.lookup" || id == "sql.editQuery" || id == "view.content" || id == "ai.ask");
        sql.Items.Should().HaveCountLessThanOrEqualTo(8);
    }

    [Fact]
    public void Default_ai_settings_are_off_and_endpoints_must_be_https()
    {
        var settings = ConfigParser.ParseSettings(DefaultConfig.SettingsJson).Value!;
        settings.AiEndpoint.Should().BeEmpty();
        settings.AiModel.Should().BeEmpty();

        ConfigParser.ParseSettings("""{ "aiEndpoint": "https://api.example.com/v1", "aiModel": "gpt" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "aiEndpoint": "http://localhost:11434/v1" }""").IsSuccess.Should().BeTrue();
        ConfigParser.ParseSettings("""{ "aiEndpoint": "http://api.example.com/v1" }""").Errors.Should().Contain(e => e.Message.Contains("aiEndpoint"));
        ConfigParser.ParseSettings("""{ "aiEndpoint": "api.example.com" }""").Errors.Should().Contain(e => e.Message.Contains("aiEndpoint"));
    }

    [Fact]
    public void Default_settings_use_alt_1_2_and_3()
    {
        var settings = ConfigParser.ParseSettings(DefaultConfig.SettingsJson).Value!;

        settings.Hotkey.Should().Be("Alt+1");
        settings.ClipboardHotkey.Should().Be("Alt+2");
        settings.CaptureHotkey.Should().Be("Alt+3");
        new AppSettings().Should().BeEquivalentTo(new { settings.Hotkey, settings.ClipboardHotkey, settings.CaptureHotkey });
        settings.CaptureFolder.Should().BeEmpty();
    }

    [Fact]
    public void Default_ring_has_a_snap_submenu_with_every_capture_mode()
    {
        var snap = DefaultConfig.Rings.Default.Items.Single(i => i.Title == "Snap");

        snap.Items!.Select(i => i.ActionId).Should().Contain(["capture.region", "capture.window", "capture.screen", "capture.text", "capture.color"]);
        DefaultConfig.Rings.Default.Items.Should().HaveCountLessThanOrEqualTo(8);
    }

    [Fact]
    public void Minimal_rings_file_is_valid()
    {
        ConfigParser.ParseRings(MinimalRings).IsSuccess.Should().BeTrue();
    }

    [Fact]
    public void Missing_rings_array_is_an_error()
    {
        ConfigParser.ParseRings("{}").Errors.Should().ContainSingle(e => e.Message.Contains("\"rings\""));
    }

    [Fact]
    public void Settings_parse_with_defaults_for_missing_values()
    {
        var result = ConfigParser.ParseSettings("""{ "hotkey": "Win+Shift+H" }""");

        result.Value.Should().Be(AppSettings.Default with { Hotkey = "Win+Shift+H" });
    }

    [Fact]
    public void Settings_accept_the_phase_1_HaloDesk_wrapper()
    {
        var result = ConfigParser.ParseSettings("""{ "HaloDesk": { "Hotkey": "Ctrl+Alt+F12", "ReduceMotion": true } }""");

        result.Value.Should().Be(AppSettings.Default with { Hotkey = "Ctrl+Alt+F12", ReduceMotion = true });
    }

    [Theory]
    [InlineData("""{ "hotkey": "Space" }""", "hotkey")]
    [InlineData("""{ "theme": "Purple" }""", "theme")]
    [InlineData("""{ "reduceMotion": "yes" }""", "")]
    [InlineData("""{ "hotkey": """, "")]
    public void Invalid_settings_are_rejected(string json, string mentions)
    {
        var result = ConfigParser.ParseSettings(json);

        result.IsSuccess.Should().BeFalse();
        result.Errors[0].File.Should().Be("settings.json");
        if (mentions.Length > 0)
        {
            result.Errors[0].Message.Should().Contain(mentions);
        }
    }

    [Fact]
    public void Settings_round_trip_through_serialize()
    {
        var settings = new AppSettings { Hotkey = "Ctrl+Shift+K", ReduceMotion = true, Theme = "Dark" };

        ConfigParser.ParseSettings(ConfigParser.Serialize(settings)).Value.Should().Be(settings);
    }
}
