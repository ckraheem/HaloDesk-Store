using HaloDesk.Actions.Clipboard;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Clipboard;

public sealed class SqlQueryFolderTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "halodesk-queries-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public async Task The_built_in_customer_query_is_written_on_first_use()
    {
        var folder = new SqlQueryFolder(_dir);

        var (query, error) = await folder.ReadAsync("customer.sql", TestContext.Current.CancellationToken);

        error.Should().BeNull();
        query.Should().Contain("DECLARE @CustomerNo NVARCHAR(50) = {text};").And.Contain("dbo.OrderLines");
        File.Exists(Path.Combine(_dir, "customer.sql")).Should().BeTrue();
    }

    [Fact]
    public async Task An_edited_file_is_read_as_is_and_never_overwritten()
    {
        Directory.CreateDirectory(_dir);
        await File.WriteAllTextAsync(Path.Combine(_dir, "customer.sql"), "SELECT {text};", TestContext.Current.CancellationToken);
        var folder = new SqlQueryFolder(_dir);

        (await folder.ReadAsync("customer.sql", TestContext.Current.CancellationToken)).Query.Should().Be("SELECT {text};");
        await folder.EnsureAsync("customer.sql", TestContext.Current.CancellationToken);
        (await File.ReadAllTextAsync(Path.Combine(_dir, "customer.sql"), TestContext.Current.CancellationToken)).Should().Be("SELECT {text};");
    }

    [Fact]
    public async Task A_missing_file_without_a_sample_is_reported()
    {
        var (query, error) = await new SqlQueryFolder(_dir).ReadAsync("fees.sql", TestContext.Current.CancellationToken);

        query.Should().BeNull();
        error.Should().Contain("fees.sql");
    }

    [Fact]
    public async Task Lookup_reads_the_query_file_and_fills_the_value()
    {
        var clipboard = Substitute.For<IClipboardService>();
        var input = Substitute.For<IInputSimulator>();
        clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns("old", "C-10001");
        clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        input.SendShortcut(Arg.Any<KeyModifiers>(), Arg.Any<int>()).Returns(true);
        var action = new SqlLookupAction(clipboard, input, new SqlQueryFolder(_dir));

        var result = await action.ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["queryFile"] = "customer.sql" }, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        await clipboard.Received(1).SetTextAsync(Arg.Is<string>(q => q.Contains("= 'C-10001';") && !q.Contains("{text}")), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Edit_query_writes_the_sample_and_opens_it()
    {
        var launcher = Substitute.For<IProcessLauncher>();
        var action = new SqlEditQueryAction(new SqlQueryFolder(_dir), launcher);

        var result = await action.ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["queryFile"] = "customers.sql" }, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        launcher.Received(1).Start(Arg.Is<ProcessLaunchRequest>(r => r.FileName == Path.Combine(_dir, "customers.sql") && r.UseShellExecute));
        (await action.ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["queryFile"] = "nope.sql" }, TestContext.Current.CancellationToken))
            .Success.Should().BeFalse();
    }
}
