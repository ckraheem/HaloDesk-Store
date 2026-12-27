using HaloDesk.Core.Config;
using HaloDesk.Core.Rings.Editing;

namespace HaloDesk.Core.Tests.Rings;

/// <summary>The ring editor for people who never saw rings.json: settings with names, lists and limits.</summary>
public class EasyEditorTests
{
    public static TheoryData<string> Actions() => [.. ActionCatalog.All.Keys];

    private static FieldDraft Field(SliceDraft slice, string key) => new(slice, ActionCatalog.Find(slice.ActionId).Fields.Single(f => f.Key == key));

    [Theory]
    [MemberData(nameof(Actions))]
    public void A_new_slice_works_at_once_or_says_what_is_missing(string id)
    {
        var info = ActionCatalog.Find(id);
        info.Description.Should().NotBeEmpty();
        ActionCatalog.Groups.Should().Contain(info.Group);

        var slice = SliceDraft.ForAction(id);
        var asks = info.Fields.Any(f => f.Missing is not null && f.Start is null);
        (slice.Problem is not null).Should().Be(asks);
        foreach (var field in info.Fields.Where(f => f.Kind is FieldKind.Choice or FieldKind.Number && f.ChoiceSource is null))
        {
            field.Choices.Should().HaveCountGreaterThan(1).And.OnlyHaveUniqueItems(c => c.Value);
            field.Choices.Select(c => c.Value).Should().Contain(field.Start ?? field.Choices[0].Value);
        }
    }

    [Fact]
    public void Shipped_rings_have_no_unfinished_slices_and_no_samples()
    {
        var draft = RingsDraft.From(DefaultConfig.Rings);
        RingWords.Unfinished(draft).Should().BeEmpty();
        RingWords.Problems(draft).Should().BeEmpty();
        DefaultConfig.RingsJson.Should().NotContain("Hello from HaloDesk").And.NotContain("you@example.com").And.NotContain("notepad");
    }

    [Fact]
    public void Shipped_rings_use_only_values_the_lists_offer()
    {
        static IEnumerable<SliceDraft> Walk(IEnumerable<SliceDraft> slices) => slices.SelectMany(s => Walk(s.Children).Prepend(s));
        foreach (var slice in RingsDraft.From(DefaultConfig.Rings).Rings.SelectMany(r => Walk(r.Slices)).Where(s => s.Kind == SliceKind.Action))
        {
            foreach (var field in ActionCatalog.Find(slice.ActionId).Fields.Where(f => f.Kind == FieldKind.Choice && f.ChoiceSource is null))
            {
                var value = slice.ArgMap().GetValueOrDefault(field.Key, string.Empty);
                (field.Choices.Any(c => c.Value == value) || field.Alternative is not null).Should().BeTrue($"{slice.ActionId} {field.Key}={value}");
            }
        }
    }

    [Fact]
    public void A_choice_names_the_slice_until_the_user_does()
    {
        var slice = SliceDraft.ForAction("image.convert");
        slice.Title.Should().Be("PNG");
        Field(slice, "format").Value = "webp";
        slice.Title.Should().Be("WEBP");
        slice.Title = "For the website";
        Field(slice, "format").Value = "jpg";
        slice.Title.Should().Be("For the website");
        slice.ToItem().Args.Should().BeEquivalentTo(new Dictionary<string, string> { ["format"] = "jpg" });
    }

    [Fact]
    public void A_program_is_named_after_its_file()
    {
        var slice = SliceDraft.ForAction("launch.app");
        slice.Problem.Should().Be("Choose a program from the list.");
        Field(slice, "path").Value = @"C:\Program Files\Paint\paint.exe";
        slice.Title.Should().Be("Paint");
        slice.Problem.Should().BeNull();
    }

    [Theory]
    [InlineData("Thanks!", "Thanks!")]
    [InlineData("Thanks, I am on it. You will hear from me.", "Thanks, I am on…")]
    [InlineData("Meeting notes\r\nDecisions:", "Meeting notes")]
    public void A_text_is_named_after_its_first_words(string text, string title)
    {
        var slice = SliceDraft.ForAction("snippet.paste");
        var field = Field(slice, "text");
        for (var i = 1; i <= text.Length; i++)
        {
            field.Value = text[..i]; // as it is typed
        }

        slice.Title.Should().Be(title);
    }

    [Theory]
    [InlineData("example.com", "https://example.com", null)]
    [InlineData("https://example.com/a", "https://example.com/a", null)]
    [InlineData("nonsense", "nonsense", "Type a website address such as https://example.com.")]
    [InlineData("file:///c:/x", "file:///c:/x", "Type a website address such as https://example.com.")]
    public void A_website_gets_its_https(string typed, string stored, string? problem)
    {
        var slice = SliceDraft.ForAction("launch.url");
        var field = Field(slice, "url");
        field.Value = typed;
        field.Value.Should().Be(stored);
        field.Problem.Should().Be(problem);
    }

    [Theory]
    [InlineData("25", true)]
    [InlineData("", true)]
    [InlineData("0", false)]
    [InlineData("181", false)]
    [InlineData("ten", false)]
    public void Numbers_have_limits(string typed, bool fine)
    {
        var slice = SliceDraft.ForAction("focus.start");
        Field(slice, "minutes").Value = typed;
        (slice.Problem is null).Should().Be(fine);
    }

    [Fact]
    public void Only_values_are_typed_everything_else_is_a_list()
    {
        var typed = ActionCatalog.All.Values.SelectMany(a => a.Fields.Where(f => !f.IsList).Select(f => $"{a.Id} {f.Key}"));
        typed.Should().BeEquivalentTo("launch.url url", "snippet.paste text", "snippet.copy text", "cmd.run arg", "sql.lookup query", "sql.copy text");
    }

    [Fact]
    public void A_value_from_a_file_dialog_joins_the_list_and_a_closing_list_clears_nothing()
    {
        var slice = SliceDraft.ForAction("launch.path");
        var field = Field(slice, "path");
        field.Choices[0].Should().Be(new FieldChoice(string.Empty, "Choose…"));
        field.Value = @"%USERPROFILE%\Downloads";
        slice.Title.Should().Be("Downloads");
        field.Value = @"D:\Work\Offers";
        field.Choices.Should().Contain(new FieldChoice(@"D:\Work\Offers", "Offers"));
        slice.Title.Should().Be("Offers");
        field.Value = null!;
        field.Value.Should().Be(@"D:\Work\Offers");
    }

    [Fact]
    public void The_second_line_follows_the_number()
    {
        var slice = SliceDraft.ForAction("image.resize");
        slice.Subtitle.Should().Be("50%");
        Field(slice, "percent").Value = "25";
        slice.Subtitle.Should().Be("25%");
        slice.Args[0].Value = "33"; // from a hand-edited file
        Field(slice, "percent").Choices[0].Should().Be(new FieldChoice("33", "33%"));
        ActionCatalog.NumberLabel(1800, "seconds").Should().Be("30 minutes");
    }

    [Fact]
    public void Arguments_without_a_question_are_kept_and_shown()
    {
        var slice = SliceDraft.ForAction("sql.lookup");
        slice.Args.Add(new ArgDraft("pattern", "^[0-9]+$"));
        slice.OtherArgs().Should().ContainSingle(a => a.Key == "pattern");
        SliceDraft.ForAction("cmd.run").OtherArgs().Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(Actions))]
    public void Every_action_says_when_and_how(string id)
    {
        const string Open = "Press Alt+1, then click \"X\".";
        var guide = ActionGuide.For(id, SliceDraft.ForAction(id).ArgMap(), Open);
        guide.When.Should().NotBeEmpty();
        guide.Steps.Should().Contain(Open).And.HaveCountGreaterThan(1);
        guide.Steps.Should().OnlyContain(s => s.EndsWith('.'));
        (guide.Before + guide.After + guide.When + string.Concat(guide.Steps)).Should().NotContain("argument");
    }

    [Fact]
    public void The_steps_follow_the_settings()
    {
        var slice = SliceDraft.ForAction("clipboard.plainText");
        ActionGuide.For(slice.ActionId, slice.ArgMap(), "Open.").Steps.Should().Equal("Copy the text (Ctrl+C).", "Click where you want to have it.", "Open.", "The result is typed there.");
        Field(slice, "source").Value = "selection";
        ActionGuide.For(slice.ActionId, slice.ArgMap(), "Open.").Steps.Should().Equal("Select the text with the mouse.", "Open.", "The selected text changes in place.");
        Field(slice, "output").Value = "copy";
        ActionGuide.For(slice.ActionId, slice.ArgMap(), "Open.").Steps[^1].Should().Contain("Ctrl+V");
    }

    [Fact]
    public void Lines_become_separate_arguments_and_back()
    {
        var slice = SliceDraft.ForAction("cmd.run");
        var words = Field(slice, "arg");
        words.Value = "build\r\n-c\r\nRelease\r\n";
        slice.ArgMap().Should().Contain("arg1", "build").And.Contain("arg2", "-c").And.Contain("arg3", "Release").And.NotContainKey("arg4");
        words.Value.Should().Be("build\r\n-c\r\nRelease");
        words.Value = "test";
        slice.ArgMap().Should().Contain("arg1", "test").And.NotContainKey("arg2");
    }

    [Fact]
    public void Values_from_a_hand_edited_file_stay()
    {
        var slice = SliceDraft.ForAction("image.convert");
        slice.Args[0].Value = "jpeg";
        slice.Args.Add(new ArgDraft("future", "1"));
        var field = Field(slice, "format");
        field.Choices[0].Should().Be(new FieldChoice("jpeg", "jpeg"));
        field.Value.Should().Be("jpeg");
        slice.ToItem().Args.Should().Contain("future", "1");
    }

    [Fact]
    public void Problems_are_told_in_plain_words()
    {
        var draft = RingsDraft.From(DefaultConfig.Rings);
        draft.Rings.Add(new RingDraft("Work"));
        var problems = RingWords.Problems(draft);
        problems.Should().Contain(p => p.StartsWith("Work: choose an app or a file type", StringComparison.Ordinal)).And.Contain("Work: Add at least one slice.");
        problems.Should().NotContain(p => p.Contains("match", StringComparison.Ordinal) || p.Contains("rings[", StringComparison.Ordinal));
        ConfigParser.Validate(draft.ToDocument()).Should().NotBeEmpty();

        draft.Rings[^1].Processes.Add("winword");
        draft.Rings[^1].Slices.Add(SliceDraft.ForAction("launch.url"));
        RingWords.Problems(draft).Should().BeEmpty();
        ConfigParser.Validate(draft.ToDocument()).Should().BeEmpty();
        draft.Rings[^1].Opens.Should().Be("Word");
        RingWords.Unfinished(draft).Should().Equal("Work: Type the website address to open.");
    }
}
