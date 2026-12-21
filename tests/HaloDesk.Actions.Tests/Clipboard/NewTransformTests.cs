using HaloDesk.Actions.Clipboard;
using HaloDesk.Actions.Clipboard.Transforms;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Input;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.Time.Testing;
using NSubstitute;

namespace HaloDesk.Actions.Tests.Clipboard;

public class NewTransformTests
{
    private static readonly TimeZoneInfo Dubai = TimeZoneInfo.CreateCustomTimeZone("UTC+4", TimeSpan.FromHours(4), "UTC+4", "UTC+4");

    // Unix time

    [Theory]
    [InlineData("1761645792", "2025-10-28 14:03:12 +04:00")]
    [InlineData(" 1761645792000 ", "2025-10-28 14:03:12 +04:00")] // milliseconds
    [InlineData("0", "1970-01-01 04:00:00 +04:00")]
    [InlineData("2025-10-28 14:03:12", "1761645792")] // local time in the zone
    [InlineData("2025-10-28T10:03:12Z", "1761645792")]
    public void Unix_time_converts_both_ways(string input, string expected) =>
        new UnixTimeTransform(Dubai).Transform(input).Output.Should().Be(expected);

    [Theory]
    [InlineData("hello")]
    [InlineData("99999999999999999999")]
    public void Unix_time_rejects_other_text(string input) => new UnixTimeTransform(Dubai).Transform(input).Success.Should().BeFalse();

    // JWT

    private static readonly string Token =
        Base64Url("""{"alg":"HS256","typ":"JWT"}""") + "." + Base64Url("""{"sub":"42","name":"Sara","exp":1761645792}""") + ".c2ln";

    private static string Base64Url(string json) =>
        Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(json)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    [Fact]
    public void Jwt_shows_header_claims_and_local_times()
    {
        var clock = new FakeTimeProvider(DateTimeOffset.FromUnixTimeSeconds(1761645792 + 60));

        var output = new JwtDecodeTransform(Dubai, clock).Transform("Bearer " + Token).Output!;

        output.Should().Contain("\"alg\": \"HS256\"").And.Contain("\"name\": \"Sara\"");
        output.Should().Contain("\"exp\": \"2025-10-28 14:03:12 +04:00 (expired)\"");
        output.Should().Contain("\"signature\": \"present, not verified\"");
    }

    [Theory]
    [InlineData("not a token")]
    [InlineData("a.b.c.d")]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.!!!.x")]
    public void Jwt_rejects_other_text(string input) =>
        new JwtDecodeTransform(Dubai, TimeProvider.System).Transform(input).Success.Should().BeFalse();

    // SQL lookup

    [Theory]
    [InlineData("WHERE No = {value}", "20231234", "WHERE No = 20231234")]
    [InlineData("WHERE No = {value}", "ST-001", "WHERE No = 'ST-001'")]
    [InlineData("WHERE No = {text}", "20231234", "WHERE No = '20231234'")]
    [InlineData("WHERE Name = {text}", "O'Brien", "WHERE Name = 'O''Brien'")] // a value can never end its literal
    [InlineData("WHERE No IN ({values})", "CustomerNo\r\n101\r\n102\r\nNULL", "WHERE No IN (101, 102)")]
    [InlineData("DECLARE @n nvarchar(50) = {text}; SELECT @n, {value}", " 7 \r\n", "DECLARE @n nvarchar(50) = '7'; SELECT @n, 7")]
    public void Lookup_fills_the_template(string template, string copied, string expected) =>
        SqlLookupTemplate.Fill(template, copied).Output.Should().Be(expected);

    [Theory]
    [InlineData("SELECT 1", "5", "placeholder")]
    [InlineData("WHERE No = {value}", "1\r\n2", "one value")]
    [InlineData("WHERE No = {value}", "  ", "Select")]
    public void Lookup_explains_what_is_wrong(string template, string copied, string error) =>
        SqlLookupTemplate.Fill(template, copied).Error.Should().ContainEquivalentOf(error);

    [Fact]
    public void Lookup_checks_the_pattern()
    {
        SqlLookupTemplate.Fill("= {value}", "20231234", @"^\d{8}$").Success.Should().BeTrue();
        SqlLookupTemplate.Fill("= {value}", "hello", @"^\d{8}$").Error.Should().Contain("doesn't look like");
        SqlLookupTemplate.Fill("= {value}", "1", "([").Error.Should().Contain("not a valid regular expression");
    }

    [Fact]
    public async Task Lookup_action_opens_a_new_query_window_and_pastes()
    {
        var clipboard = Substitute.For<IClipboardService>();
        var input = Substitute.For<IInputSimulator>();
        clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns("old", "20231234");
        clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        input.SendShortcut(Arg.Any<KeyModifiers>(), Arg.Any<int>()).Returns(true);
        var args = new Dictionary<string, string> { ["query"] = "SELECT * FROM S WHERE No = {value};" };

        var result = await new SqlLookupAction(clipboard, input).ExecuteAsync(ActionContext.Empty, args, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        result.Message.Should().Contain("F5");
        Received.InOrder(() =>
        {
            input.SendShortcut(KeyModifiers.Control, 'C');
            clipboard.SetTextAsync("SELECT * FROM S WHERE No = 20231234;", Arg.Any<CancellationToken>());
            input.SendShortcut(KeyModifiers.Control, 'N');
            input.SendShortcut(KeyModifiers.Control, 'V');
        });
    }

    // Output modes

    [Fact]
    public async Task Output_view_copies_and_opens_the_viewer()
    {
        var clipboard = Substitute.For<IClipboardService>();
        var input = Substitute.For<IInputSimulator>();
        var viewer = Substitute.For<IContentViewer>();
        clipboard.GetTextAsync(Arg.Any<CancellationToken>()).Returns(Token);
        clipboard.SetTextAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(true);
        viewer.ShowAsync(Arg.Any<ViewerContent>(), Arg.Any<CancellationToken>()).Returns((string?)null);

        var action = new TextTransformAction(new JwtDecodeTransform(), clipboard, input, viewer);
        var result = await action.ExecuteAsync(ActionContext.Empty, new Dictionary<string, string> { ["output"] = "view" }, TestContext.Current.CancellationToken);

        result.Success.Should().BeTrue();
        await viewer.Received(1).ShowAsync(Arg.Is<ViewerContent>(c => c.Title == "Decode JWT" && c.Text.Contains("Sara")), Arg.Any<CancellationToken>());
        input.DidNotReceive().SendShortcut(KeyModifiers.Control, 'V');
    }

    [Fact]
    public void New_transforms_are_registered() =>
        ClipboardServiceCollectionExtensions.Transforms.Select(t => t.Id).Should().Contain(["clipboard.unixTime", "clipboard.jwtDecode"]);
}
