using HaloDesk.Core.Config;
using Microsoft.Extensions.Logging.Abstractions;

namespace HaloDesk.Core.Tests.Config;

public sealed class ConfigStoreTests : IDisposable
{
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(5);

    private readonly string _dir = Path.Combine(Path.GetTempPath(), "halodesk-config-" + Guid.NewGuid().ToString("N"));
    private readonly ConfigStore _store;

    public ConfigStoreTests() => _store = new ConfigStore(_dir, NullLogger<ConfigStore>.Instance, Debounce);

    public void Dispose()
    {
        _store.Dispose();
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void First_run_writes_commented_defaults_and_loads_them()
    {
        _store.Initialize();

        File.ReadAllText(Path.Combine(_dir, "rings.json")).Should().Be(DefaultConfig.RingsJson);
        File.ReadAllText(Path.Combine(_dir, "settings.json")).Should().Be(DefaultConfig.SettingsJson);
        _store.Rings.Rings.Should().HaveCount(DefaultConfig.Rings.Rings.Count);
        _store.Settings.Should().Be(AppSettings.Default);
    }

    [Fact]
    public void Existing_files_are_not_overwritten()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "settings.json"), """{ "hotkey": "Ctrl+Alt+F12" }""");

        _store.Initialize();

        File.ReadAllText(Path.Combine(_dir, "settings.json")).Should().Contain("F12");
        _store.Settings.Hotkey.Should().Be("Ctrl+Alt+F12");
    }

    [Fact]
    public void Unedited_older_default_rings_file_is_upgraded()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        var phase2 = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase2.json"));
        DefaultConfig.Sha256(phase2).Should().BeOneOf(DefaultConfig.PreviousRingsSha256);
        File.WriteAllText(path, phase2.ReplaceLineEndings("\r\n")); // line endings do not matter

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        _store.Rings.Find("Clipboard").Should().NotBeNull();
    }

    [Fact]
    public void Unedited_phase_3_default_is_upgraded_too()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase3.json")));

        _store.Initialize();

        _store.Rings.Find("Documents").Should().NotBeNull();
        _store.Rings.Find("Media").Should().NotBeNull();
    }

    [Fact]
    public void Unedited_phase_4_default_is_upgraded_to_include_snap()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase4.json")));

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        _store.Rings.Default.Items.Should().Contain(i => i.Title == "Screenshot" && i.Items!.Any(c => c.ActionId == "capture.region"));
    }

    [Fact]
    public void Unedited_phase_5_default_is_upgraded_to_include_window_and_focus()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase5.json")));

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        _store.Rings.Default.Items.Select(i => i.Title).Should().Contain(["Windows", "Focus"]);
    }

    [Fact]
    public void Unedited_phase_6_default_is_upgraded_to_include_the_dev_ring()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase6.json")));

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        _store.Rings.Find("Dev").Should().NotBeNull();
    }

    [Fact]
    public void Unedited_phase_7_default_is_upgraded_to_maximize_and_zip()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase7.json")));

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        var json = File.ReadAllText(path);
        json.Should().Contain("window.maximize").And.Contain("files.zip");
        json.Should().NotContain("window.opacity").And.NotContain("files.showInFolder");
    }

    [Fact]
    public void Unedited_phase_11_default_is_upgraded_to_the_sql_and_document_rings()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase11.json")));

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        _store.Rings.Find("SQL").Should().NotBeNull();
        _store.Rings.Find("PDF").Should().NotBeNull();
    }

    [Fact]
    public void Unedited_phase_12_default_is_upgraded_to_the_presets_slice()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase12.json")));

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        _store.Rings.Find("Images")!.Items.Should().Contain(i => i.Title == "Presets");
    }

    [Fact]
    public void Unedited_1_0_0_default_is_upgraded_to_the_productive_ring()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        File.WriteAllText(path, File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.1.0.0.json")));

        _store.Initialize();

        File.ReadAllText(path).Should().Be(DefaultConfig.RingsJson);
        _store.Rings.Default.Items.Select(i => i.Title).Should().Contain(["Copy text", "Replies", "Clean paste"]);
    }

    [Fact]
    public void Edited_1_0_0_rings_are_left_alone()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        var mine = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.1.0.0.json")).Replace("Hello from HaloDesk!", "Hello from me!", StringComparison.Ordinal);
        File.WriteAllText(path, mine);

        _store.Initialize();

        File.ReadAllText(path).Should().Be(mine);
    }

    [Fact]
    public void Saving_rings_backs_up_the_previous_file_and_applies_at_once()
    {
        _store.Initialize();
        var path = Path.Combine(_dir, "rings.json");
        var before = File.ReadAllText(path);
        var edited = _store.Rings with { Rings = [.. _store.Rings.Rings.Where(r => r.Name != "Browser")] };

        var result = _store.SaveRings(edited);

        result.IsSuccess.Should().BeTrue();
        _store.Rings.Find("Browser").Should().BeNull();
        var saved = ConfigParser.ParseRings(File.ReadAllText(path));
        saved.IsSuccess.Should().BeTrue();
        saved.Value!.Rings.Should().HaveCount(edited.Rings.Count);
        File.ReadAllText(path).Should().StartWith("// HaloDesk rings, saved by the Settings window.");
        Directory.GetFiles(_store.BackupDirectory, "rings-*.json").Should().ContainSingle()
            .Which.Should().Match(f => File.ReadAllText(f) == before);
        File.Exists(path + ".saving").Should().BeFalse();
    }

    [Fact]
    public void Invalid_rings_are_not_written()
    {
        _store.Initialize();
        var path = Path.Combine(_dir, "rings.json");
        var before = File.ReadAllText(path);

        var result = _store.SaveRings(_store.Rings with { Rings = [.. _store.Rings.Rings.Where(r => r.Name != "default")] });

        result.IsSuccess.Should().BeFalse();
        result.Errors.Should().Contain(e => e.Message.Contains("default"));
        File.ReadAllText(path).Should().Be(before);
        Directory.Exists(_store.BackupDirectory).Should().BeFalse();
    }

    [Fact]
    public void Only_the_newest_ten_backups_are_kept()
    {
        _store.Initialize();
        for (var i = 0; i < 13; i++)
        {
            _store.SaveRings(_store.Rings).IsSuccess.Should().BeTrue();
            Thread.Sleep(2); // backups are named to the millisecond
        }

        Directory.GetFiles(_store.BackupDirectory, "rings-*.json").Should().HaveCount(10);
    }

    [Fact]
    public void Saving_settings_round_trips_every_value()
    {
        _store.Initialize();
        var settings = _store.Settings with
        {
            Hotkey = "Ctrl+Shift+F9",
            ClipboardHotkey = string.Empty,
            MouseTrigger = MouseTriggers.Middle,
            GestureMode = true,
            RunAtLogin = true,
            ClipboardExcludedApps = ["KeePass", "1Password"],
            CaptureFolder = @"%USERPROFILE%\Shots",
            FocusMinutes = 50,
            LogViewer = @"C:\Tools\baretail.exe",
        };

        _store.SaveSettings(settings).IsSuccess.Should().BeTrue();

        var reloaded = ConfigParser.ParseSettings(File.ReadAllText(Path.Combine(_dir, "settings.json"))).Value!;
        ConfigParser.Serialize(reloaded).Should().Be(ConfigParser.Serialize(settings));
        reloaded.ClipboardExcludedApps.Should().Equal("KeePass", "1Password");
        _store.Settings.MouseTrigger.Should().Be(MouseTriggers.Middle);
    }

    [Fact]
    public void Presets_are_written_on_first_run_saved_with_a_backup_and_applied_at_once()
    {
        _store.Initialize();
        var path = Path.Combine(_dir, "presets.json");
        File.ReadAllText(path).Should().Be(DefaultConfig.PresetsJson);
        _store.Presets.Find("Web JPG").Should().NotBeNull();

        var edited = _store.Presets with { Presets = [new Presets.ConversionPreset { Name = "Only", Format = "webp", Quality = 60 }] };
        var result = _store.SavePresets(edited);

        result.Errors.Should().BeEmpty();
        _store.Presets.Presets.Should().ContainSingle().Which.Name.Should().Be("Only");
        PresetsParser.Parse(File.ReadAllText(path)).Value!.Presets.Should().ContainSingle();
        Directory.GetFiles(Path.Combine(_dir, "backups"), "presets-*.json").Should().ContainSingle();
    }

    [Fact]
    public void Invalid_presets_are_not_written()
    {
        _store.Initialize();
        var path = Path.Combine(_dir, "presets.json");
        var before = File.ReadAllText(path);

        var result = _store.SavePresets(new Presets.PresetsDocument { Presets = [new() { Name = "X", Format = "raw" }] });

        result.IsSuccess.Should().BeFalse();
        File.ReadAllText(path).Should().Be(before);
    }

    [Fact]
    public async Task Editing_presets_reloads_without_restart()
    {
        _store.Initialize();
        var changed = new TaskCompletionSource();
        _store.PresetsChanged += (_, _) => changed.TrySetResult();

        await File.WriteAllTextAsync(
            Path.Combine(_dir, "presets.json"),
            """{ "presets": [ { "name": "Tiny", "format": "png", "maxWidth": 64 } ] }""",
            TestContext.Current.CancellationToken);

        await changed.Task.WaitAsync(EventTimeout, TestContext.Current.CancellationToken);
        _store.Presets.Find("tiny")!.MaxWidth.Should().Be(64);
    }

    [Fact]
    public void Invalid_settings_are_not_written()
    {
        _store.Initialize();
        var path = Path.Combine(_dir, "settings.json");
        var before = File.ReadAllText(path);

        var result = _store.SaveSettings(_store.Settings with { Hotkey = "Q" });

        result.Errors.Should().ContainSingle(e => e.Message.Contains("hotkey"));
        File.ReadAllText(path).Should().Be(before);
    }

    [Fact]
    public void Edited_rings_file_is_never_upgraded()
    {
        Directory.CreateDirectory(_dir);
        var path = Path.Combine(_dir, "rings.json");
        var edited = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "TestData", "rings.phase2.json")).Replace("Notepad", "My editor", StringComparison.Ordinal);
        File.WriteAllText(path, edited);

        _store.Initialize();

        File.ReadAllText(path).Should().Be(edited);
    }

    [Fact]
    public void Invalid_file_at_startup_keeps_built_in_defaults_and_reports_error()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "rings.json"), "{ not json");
        ConfigError? reported = null;
        _store.LoadFailed += (_, e) => reported = e;

        _store.Initialize();

        reported.Should().NotBeNull();
        reported!.File.Should().Be("rings.json");
        reported.Line.Should().Be(1);
        _store.Rings.Default.Items.Should().NotBeEmpty();
    }

    [Fact]
    public async Task Editing_rings_reloads_without_restart()
    {
        _store.Initialize();
        var changed = new TaskCompletionSource();
        _store.RingsChanged += (_, _) => changed.TrySetResult();

        await File.WriteAllTextAsync(
            Path.Combine(_dir, "rings.json"),
            """{ "rings": [ { "name": "default", "items": [ { "title": "Only", "actionId": "snippet.copy" } ] } ] }""",
            TestContext.Current.CancellationToken);

        await changed.Task.WaitAsync(EventTimeout, TestContext.Current.CancellationToken);
        _store.Rings.Default.Items.Should().ContainSingle().Which.Title.Should().Be("Only");
    }

    [Fact]
    public async Task Invalid_edit_keeps_last_good_config_and_reports_the_line()
    {
        _store.Initialize();
        var before = _store.Rings;
        var failed = new TaskCompletionSource<ConfigError>();
        _store.LoadFailed += (_, e) => failed.TrySetResult(e);

        await File.WriteAllTextAsync(Path.Combine(_dir, "rings.json"), "{\n  \"rings\": [\n    oops\n  ]\n}", TestContext.Current.CancellationToken);

        var error = await failed.Task.WaitAsync(EventTimeout, TestContext.Current.CancellationToken);
        error.Line.Should().Be(3);
        _store.Rings.Should().BeSameAs(before);
    }

    [Fact]
    public async Task Editing_settings_raises_settings_changed()
    {
        _store.Initialize();
        var changed = new TaskCompletionSource();
        _store.SettingsChanged += (_, _) => changed.TrySetResult();

        await File.WriteAllTextAsync(Path.Combine(_dir, "settings.json"), """{ "theme": "Dark" }""", TestContext.Current.CancellationToken);

        await changed.Task.WaitAsync(EventTimeout, TestContext.Current.CancellationToken);
        _store.Settings.Theme.Should().Be("Dark");
    }

    [Fact]
    public async Task Rapid_saves_are_debounced_into_one_reload()
    {
        // A long debounce of its own, so a stalled CI runner cannot split the saves into two reloads.
        var debounce = TimeSpan.FromMilliseconds(750);
        using var store = new ConfigStore(_dir, NullLogger<ConfigStore>.Instance, debounce);
        store.Initialize();
        var reloads = 0;
        store.RingsChanged += (_, _) => Interlocked.Increment(ref reloads);
        var path = Path.Combine(_dir, "rings.json");

        for (var i = 0; i < 5; i++)
        {
            await File.WriteAllTextAsync(path, DefaultConfig.RingsJson, TestContext.Current.CancellationToken);
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        await Task.Delay(debounce * 4, TestContext.Current.CancellationToken);
        reloads.Should().Be(1);
    }
}
