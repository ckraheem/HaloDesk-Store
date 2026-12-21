using HaloDesk.Core.Actions;
using HaloDesk.Core.Config;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Projects;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace HaloDesk.Core.Tests.Projects;

public sealed class ProjectFolderResolverTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("halodesk-projects-").FullName;
    private readonly IConfigStore _config = Substitute.For<IConfigStore>();
    private readonly IVisualStudioProbe _visualStudio = Substitute.For<IVisualStudioProbe>();

    public ProjectFolderResolverTests() => Use(AppSettings.Default with { ProjectRoots = [_root] });

    public void Dispose() => Directory.Delete(_root, recursive: true);

    // ---- Folder search ----

    [Fact]
    public void Finds_a_folder_by_name_one_or_two_levels_down()
    {
        var direct = Folder("HaloDesk");
        var nested = Folder(@"Team\Billing");

        ProjectFolderSearch.Find("halodesk", [_root]).Should().Be(direct);
        ProjectFolderSearch.Find("Billing", [_root]).Should().Be(nested);
    }

    [Fact]
    public void Finds_a_folder_by_its_solution_name()
    {
        var folder = Folder(@"Shop Repo\WEB_UI");
        File.WriteAllText(Path.Combine(folder, "PACE_WEBUI.sln"), string.Empty);

        ProjectFolderSearch.Find("PACE_WEBUI", [_root]).Should().Be(folder);
    }

    [Fact]
    public void Skips_build_output_and_hidden_folders()
    {
        Folder(@"App\bin\Tools");
        Folder(@".cache\Tools");

        ProjectFolderSearch.Find("Tools", [_root]).Should().BeNull();
    }

    [Fact]
    public void Missing_roots_are_ignored() =>
        ProjectFolderSearch.Find("HaloDesk", [Path.Combine(_root, "missing")]).Should().BeNull();

    [Fact]
    public void Solution_and_project_files_stand_for_their_folder()
    {
        var folder = Folder("HaloDesk");
        var solution = Path.Combine(folder, "HaloDesk.sln");
        File.WriteAllText(solution, string.Empty);
        File.WriteAllText(Path.Combine(folder, "notes.txt"), string.Empty);

        ProjectFolderResolver.FolderOf(solution).Should().Be(folder);
        ProjectFolderResolver.FolderOf(folder + "\\").Should().Be(folder);
        ProjectFolderResolver.FolderOf(Path.Combine(folder, "notes.txt")).Should().BeNull();
        ProjectFolderResolver.FolderOf("HaloDesk").Should().BeNull();
    }

    [Fact]
    public void Roots_include_the_folder_above_the_fallback_project()
    {
        var roots = ProjectFolderResolver.Roots(AppSettings.Default with { ProjectRoots = [_root], ProjectFolder = @"F:\source\HaloDesk" });

        roots[0].Should().Be(_root);
        roots.Should().Contain(@"F:\source");
    }

    // ---- Resolver ----

    [Fact]
    public async Task Visual_studio_is_asked_for_its_solution_first()
    {
        var solution = Folder(@"Shop Repo\APP_SERVER");
        _visualStudio.GetSolutionPathAsync(42, Arg.Any<TimeSpan>()).Returns(Path.Combine(solution, "PACE_APPLICATION.sln"));
        File.WriteAllText(Path.Combine(solution, "PACE_APPLICATION.sln"), string.Empty);

        var folder = await Resolver().ResolveAsync(Window("devenv", "Other - Microsoft Visual Studio", 42), TestContext.Current.CancellationToken);

        folder.Should().Be(new ProjectFolder(solution, ProjectFolderSource.VisualStudio));
    }

    [Fact]
    public async Task Without_an_answer_from_visual_studio_the_title_is_used()
    {
        var expected = Folder("HaloDesk");
        _visualStudio.GetSolutionPathAsync(default, default).ReturnsForAnyArgs((string?)null);

        var folder = await Resolver().ResolveAsync(Window("devenv", "HaloDesk - Microsoft Visual Studio", 7), TestContext.Current.CancellationToken);

        folder.Should().Be(new ProjectFolder(expected, ProjectFolderSource.WindowTitle));
    }

    [Fact]
    public async Task Two_code_windows_get_their_own_projects()
    {
        var first = Folder("HaloDesk");
        var second = Folder(@"Web\Portal");
        var resolver = Resolver();

        var a = await resolver.ResolveAsync(Window("Code", "App.cs - HaloDesk - Visual Studio Code", 1), TestContext.Current.CancellationToken);
        var b = await resolver.ResolveAsync(Window("Code", "index.ts - Portal - Visual Studio Code", 2), TestContext.Current.CancellationToken);

        a!.Path.Should().Be(first);
        b!.Path.Should().Be(second);
        b.Name.Should().Be("Portal");
    }

    [Fact]
    public async Task A_full_path_in_the_title_wins_over_the_search()
    {
        var elsewhere = Directory.CreateTempSubdirectory("halodesk-elsewhere-").FullName;
        try
        {
            var folder = await Resolver().ResolveAsync(Window("Code", $"App.cs - {elsewhere} - Visual Studio Code", 3), TestContext.Current.CancellationToken);

            folder.Should().Be(new ProjectFolder(elsewhere, ProjectFolderSource.WindowTitle));
        }
        finally
        {
            Directory.Delete(elsewhere);
        }
    }

    [Fact]
    public async Task Other_windows_fall_back_to_the_project_folder_setting()
    {
        Use(AppSettings.Default with { ProjectRoots = [_root], ProjectFolder = @"%SystemRoot%" });

        var folder = await Resolver().ResolveAsync(Window("WindowsTerminal", "PowerShell", 4), TestContext.Current.CancellationToken);

        folder.Should().Be(new ProjectFolder(Environment.ExpandEnvironmentVariables("%SystemRoot%"), ProjectFolderSource.Setting));
    }

    [Fact]
    public async Task Nothing_found_and_no_setting_gives_null() =>
        (await Resolver().ResolveAsync(Window("Code", "App.cs - NoSuchProject - Visual Studio Code", 5), TestContext.Current.CancellationToken)).Should().BeNull();

    [Fact]
    public async Task Answers_are_kept_per_window_and_can_be_peeked()
    {
        Folder("HaloDesk");
        var resolver = Resolver();
        var window = Window("Code", "HaloDesk - Visual Studio Code", 6);

        resolver.TryPeek(window, out _).Should().BeFalse();
        await resolver.ResolveAsync(window, TestContext.Current.CancellationToken);
        await resolver.ResolveAsync(window, TestContext.Current.CancellationToken);

        resolver.TryPeek(window, out var peeked).Should().BeTrue();
        peeked!.Name.Should().Be("HaloDesk");
        resolver.TryPeek(window with { ForegroundWindowTitle = "Other - Visual Studio Code" }, out _).Should().BeFalse();
    }

    [Fact]
    public async Task A_failing_visual_studio_probe_never_fails_the_lookup()
    {
        var expected = Folder("HaloDesk");
        _visualStudio.GetSolutionPathAsync(default, default).ReturnsForAnyArgs<string?>(_ => throw new InvalidOperationException("busy"));

        var folder = await Resolver().ResolveAsync(Window("devenv", "HaloDesk - Microsoft Visual Studio", 8), TestContext.Current.CancellationToken);

        folder.Should().Be(new ProjectFolder(expected, ProjectFolderSource.WindowTitle));
    }

    private ProjectFolderResolver Resolver() => new(_config, NullLogger<ProjectFolderResolver>.Instance, _visualStudio);

    private void Use(AppSettings settings) => _config.Settings.Returns(settings);

    private string Folder(string relative) => Directory.CreateDirectory(Path.Combine(_root, relative)).FullName;

    private static ActionContext Window(string process, string title, nint hwnd) =>
        ActionContext.Empty with { ForegroundProcessName = process, ForegroundWindowTitle = title, ForegroundHwnd = hwnd };
}
