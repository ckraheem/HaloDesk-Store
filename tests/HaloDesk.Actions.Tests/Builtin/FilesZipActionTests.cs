using System.IO.Compression;
using HaloDesk.Actions.Builtin;
using HaloDesk.Core.Actions;

namespace HaloDesk.Actions.Tests.Builtin;

public sealed class FilesZipActionTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "halodesk-zip-" + Guid.NewGuid().ToString("N"), "Trip");

    public FilesZipActionTests() => Directory.CreateDirectory(_dir);

    public void Dispose() => Directory.Delete(Path.GetDirectoryName(_dir)!, recursive: true);

    [Fact]
    public async Task One_file_is_zipped_next_to_itself()
    {
        var photo = Write("photo.jpg", "jpeg");

        var result = await Run(photo);

        result.Success.Should().BeTrue();
        result.OutputPath.Should().Be(Path.Combine(_dir, "photo (zipped).zip"));
        Entries(result.OutputPath!).Should().Equal("photo.jpg");
        File.ReadAllText(photo).Should().Be("jpeg");
    }

    [Fact]
    public async Task Several_items_are_named_after_their_folder_and_folders_keep_their_structure()
    {
        var a = Write("a.txt", "a");
        var sub = Path.Combine(_dir, "notes");
        Directory.CreateDirectory(Path.Combine(sub, "deep"));
        File.WriteAllText(Path.Combine(sub, "deep", "b.txt"), "b");

        var result = await Run(a, sub);

        result.OutputPath.Should().Be(Path.Combine(_dir, "Trip (zipped).zip"));
        Entries(result.OutputPath!).Should().BeEquivalentTo("a.txt", "notes/deep/b.txt");
    }

    [Fact]
    public async Task An_existing_zip_is_never_overwritten()
    {
        var photo = Write("photo.jpg", "jpeg");
        var taken = Write("photo (zipped).zip", "keep me");

        var result = await Run(photo);

        result.OutputPath.Should().Be(Path.Combine(_dir, "photo (zipped 2).zip"));
        File.ReadAllText(taken).Should().Be("keep me");
    }

    [Fact]
    public async Task Missing_files_fail_without_creating_anything()
    {
        var result = await Run(Path.Combine(_dir, "gone.txt"));

        result.Success.Should().BeFalse();
        Directory.GetFiles(_dir).Should().BeEmpty();
    }

    private static List<string> Entries(string zip)
    {
        using var archive = ZipFile.OpenRead(zip);
        return [.. archive.Entries.Select(e => e.FullName)];
    }

    private static Task<ActionResult> Run(params string[] files) =>
        new FilesZipAction().ExecuteAsync(ActionContext.Empty with { SelectedFiles = files }, new Dictionary<string, string>(), TestContext.Current.CancellationToken);

    private string Write(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }
}
