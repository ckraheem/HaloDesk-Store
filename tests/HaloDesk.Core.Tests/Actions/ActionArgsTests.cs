using HaloDesk.Core.Actions;

namespace HaloDesk.Core.Tests.Actions;

public class ActionArgsTests
{
    [Fact]
    public void Get_returns_null_for_missing_or_blank_values()
    {
        var args = new Dictionary<string, string> { ["path"] = "  ", ["url"] = "https://x" };

        ActionArgs.Get(args, "path").Should().BeNull();
        ActionArgs.Get(args, "missing").Should().BeNull();
        ActionArgs.Get(args, "url").Should().Be("https://x");
    }

    [Fact]
    public void GetPositional_reads_arg1_to_argN_in_order_and_stops_at_gap()
    {
        var args = new Dictionary<string, string>
        {
            ["arg2"] = "two words",
            ["arg1"] = "--flag",
            ["arg4"] = "ignored after gap",
            ["path"] = "app.exe",
        };

        ActionArgs.GetPositional(args).Should().Equal("--flag", "two words");
    }

    [Fact]
    public void GetPositional_keeps_shell_metacharacters_as_literal_arguments()
    {
        var args = new Dictionary<string, string> { ["arg1"] = "a & del *.*", ["arg2"] = "\"quoted\"" };

        ActionArgs.GetPositional(args).Should().Equal("a & del *.*", "\"quoted\"");
    }
}
