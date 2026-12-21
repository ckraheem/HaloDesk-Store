using HaloDesk.Core.Processes;

namespace HaloDesk.Core.Tests.Processes;

public class CommandLinePreviewTests
{
    [Fact]
    public void Plain_arguments_are_not_quoted() =>
        CommandLinePreview.Format("git", ["pull", "--ff-only"]).Should().Be("git pull --ff-only");

    [Theory]
    [InlineData("/apppool.name:My Pool", "\"/apppool.name:My Pool\"")]
    [InlineData("", "\"\"")]
    [InlineData("say \"hi\"", "\"say \\\"hi\\\"\"")]
    [InlineData(@"C:\a b\", "\"C:\\a b\\\\\"")] // a trailing backslash is doubled so it does not escape the closing quote
    [InlineData(@"C:\no-space\", @"C:\no-space\")] // no quotes needed, backslashes kept as they are
    [InlineData("& calc", "\"& calc\"")] // shell characters are just text: nothing runs through a shell
    public void Arguments_are_quoted_like_ArgumentList_does(string argument, string expected) =>
        CommandLinePreview.Format("x", [argument]).Should().Be("x " + expected);

    [Fact]
    public void Program_paths_with_spaces_are_quoted() =>
        CommandLinePreview.Format(@"C:\Program Files\Git\bin\git.exe", ["status"]).Should().Be("\"C:\\Program Files\\Git\\bin\\git.exe\" status");
}
