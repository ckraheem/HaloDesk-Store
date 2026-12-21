using System.Text.Json;
using HaloDesk.Core.Ai;
using HaloDesk.Core.Imaging;

namespace HaloDesk.Core.Tests.Ai;

public class AiChatTests
{
    [Theory]
    [InlineData("https://api.example.com/v1", "https://api.example.com/v1/chat/completions")]
    [InlineData("https://api.example.com/v1/", "https://api.example.com/v1/chat/completions")]
    [InlineData("https://api.example.com/v1/chat/completions", "https://api.example.com/v1/chat/completions")]
    [InlineData("https://x.openai.azure.com/openai/deployments/m?api-version=2024-10-21", "https://x.openai.azure.com/openai/deployments/m/chat/completions?api-version=2024-10-21")]
    [InlineData("http://localhost:11434/v1", "http://localhost:11434/v1/chat/completions")]
    public void Chat_url_adds_chat_completions(string endpoint, string expected) => AiChat.ChatUrl(endpoint)!.ToString().Should().Be(expected);

    [Theory]
    [InlineData("")]
    [InlineData("api.example.com/v1")]
    [InlineData("http://api.example.com/v1")] // code must not travel in clear text
    [InlineData("ftp://api.example.com")]
    [InlineData("https://user:pass@api.example.com/v1")]
    public void Chat_url_rejects_unsafe_endpoints(string endpoint) => AiChat.ChatUrl(endpoint).Should().BeNull();

    [Fact]
    public void Request_holds_the_model_instruction_and_code()
    {
        using var json = JsonDocument.Parse(AiChat.BuildRequest("gpt-x", "Explain.", "SELECT \"x\"", "Ssms"));
        var root = json.RootElement;

        root.GetProperty("model").GetString().Should().Be("gpt-x");
        var messages = root.GetProperty("messages");
        messages[0].GetProperty("role").GetString().Should().Be("system");
        messages[1].GetProperty("content").GetString().Should().Contain("Explain.").And.Contain("selected in Ssms").And.Contain("SELECT \"x\"");
    }

    [Fact]
    public void Answer_and_error_are_read_from_the_response()
    {
        AiChat.ParseAnswer("""{"choices":[{"message":{"role":"assistant","content":"It counts rows."}}]}""").Should().Be("It counts rows.");
        AiChat.ParseAnswer("""{"choices":[]}""").Should().BeNull();
        AiChat.ParseAnswer("not json").Should().BeNull();
        AiChat.ParseError("""{"error":{"message":"Invalid model"}}""").Should().Be("Invalid model");
        AiChat.ParseError("""{"error":"quota"}""").Should().Be("quota");
        AiChat.ParseError("<html>").Should().BeNull();
    }

    [Fact]
    public void Built_in_prompts_exist()
    {
        AiChat.Prompts.Keys.Should().Contain(["explain", "review", "optimizeSql", "comment"]);
        AiChat.Prompts.ContainsKey("OPTIMIZESQL").Should().BeTrue();
    }

    [Theory]
    [InlineData(0xFF1E90FFu, "hex", "#1E90FF")]
    [InlineData(0xFF1E90FFu, "rgb", "rgb(30, 144, 255)")]
    [InlineData(0xFF1E90FFu, "hsl", "hsl(210, 100%, 56%)")]
    [InlineData(0xFF808080u, "hsl", "hsl(0, 0%, 50%)")]
    [InlineData(0xFFFF0000u, null, "#FF0000")]
    public void Colors_are_written_as_text(uint argb, string? format, string expected) => ColorText.Format(argb, format).Should().Be(expected);
}
