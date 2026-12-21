using HaloDesk.Core.Projects;

namespace HaloDesk.Core.Tests.Projects;

public class ProjectTitleParserTests
{
    [Theory]
    [InlineData("HaloDesk - Microsoft Visual Studio", "HaloDesk")]
    [InlineData("PACE_APPLICATION - FIN_AR_INVOICE_HEADERDAC.cs - Microsoft Visual Studio", "PACE_APPLICATION")]
    [InlineData("PACE_WEBUI (Running) - sisGPAReport.aspx.cs - Microsoft Visual Studio", "PACE_WEBUI")]
    [InlineData("HaloDesk (Debugging) - Microsoft Visual Studio (Administrator)", "HaloDesk")]
    public void Visual_studio_titles_give_the_solution_name(string title, string expected) =>
        ProjectTitleParser.Parse("devenv", title).Names.Should().Equal(expected);

    [Fact]
    public void A_visual_studio_title_without_the_app_name_says_nothing() =>
        ProjectTitleParser.Parse("devenv", "Options").IsEmpty.Should().BeTrue();

    [Theory]
    [InlineData("Program.cs - HaloDesk - Visual Studio Code", new[] { "HaloDesk" })]
    [InlineData("● Program.cs - HaloDesk - Visual Studio Code", new[] { "HaloDesk" })]
    [InlineData("HaloDesk - Visual Studio Code", new[] { "HaloDesk" })]
    [InlineData("Program.cs - HaloDesk - Work - Visual Studio Code", new[] { "HaloDesk", "Work" })]
    [InlineData("Program.cs - HaloDesk - Visual Studio Code - Insiders", new[] { "HaloDesk" })]
    public void Code_titles_give_the_folder_name_first(string title, string[] expected) =>
        ProjectTitleParser.Parse("Code", title).Names.Should().Equal(expected);

    [Fact]
    public void Code_with_root_path_in_the_title_gives_the_full_path()
    {
        var hint = ProjectTitleParser.Parse("Code", @"Program.cs - F:\source\HaloDesk - Visual Studio Code");

        hint.Paths.Should().Equal(@"F:\source\HaloDesk");
        hint.Names.Should().NotContain(@"F:\source\HaloDesk");
    }

    [Theory]
    [InlineData("HaloDesk \u2013 RingEditorView.xaml", "HaloDesk")]
    [InlineData("HaloDesk - RingEditorView.xaml", "HaloDesk")]
    public void Rider_titles_give_the_solution_name(string title, string expected) =>
        ProjectTitleParser.Parse("rider64", title).Names.Should().Equal(expected);

    [Fact]
    public void A_bracketed_path_is_read_as_a_path() =>
        ProjectTitleParser.Parse("rider64", "HaloDesk [F:\\source\\HaloDesk] \u2013 App.xaml").Paths.Should().Equal(@"F:\source\HaloDesk");

    [Fact]
    public void Terminals_only_give_paths()
    {
        var hint = ProjectTitleParser.Parse("WindowsTerminal", @"Administrator: F:\source\HaloDesk");

        hint.Paths.Should().Equal(@"F:\source\HaloDesk");
        hint.Names.Should().BeEmpty();
    }

    [Fact]
    public void Other_apps_give_no_names() =>
        ProjectTitleParser.Parse("chrome", "HaloDesk - Google Chrome").IsEmpty.Should().BeTrue();

    [Fact]
    public void An_empty_title_says_nothing() =>
        ProjectTitleParser.Parse("Code", " ").IsEmpty.Should().BeTrue();
}
