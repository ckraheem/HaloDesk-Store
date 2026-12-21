using HaloDesk.Core.Focus;

namespace HaloDesk.Core.Tests.Focus;

public sealed class FocusLogTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("halodesk-focus-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    [Fact]
    public void Rows_hold_only_times_and_minutes()
    {
        var start = new DateTimeOffset(2026, 10, 22, 9, 0, 0, TimeSpan.FromHours(4));
        var session = new FocusCompletion(FocusPhase.Focus, start, start.AddMinutes(25), TimeSpan.FromMinutes(25), TimeSpan.FromMinutes(5));

        var row = FocusLog.FormatRow(session).Split(',');

        row.Should().HaveCount(3);
        DateTimeOffset.Parse(row[0], System.Globalization.CultureInfo.InvariantCulture).Should().Be(start);
        DateTimeOffset.Parse(row[1], System.Globalization.CultureInfo.InvariantCulture).Should().Be(start.AddMinutes(25));
        row[2].Should().Be("25");
    }

    [Fact]
    public void Append_writes_the_header_once()
    {
        var path = Path.Combine(_dir, "sub", "focus-log.csv");
        var now = DateTimeOffset.Now;
        var session = new FocusCompletion(FocusPhase.Focus, now, now.AddMinutes(50), TimeSpan.FromMinutes(50), TimeSpan.Zero);

        FocusLog.Append(path, session);
        FocusLog.Append(path, session);

        var lines = File.ReadAllLines(path);
        lines.Should().HaveCount(3);
        lines[0].Should().Be(FocusLog.Header);
        lines[1].Should().EndWith(",50");
    }
}
