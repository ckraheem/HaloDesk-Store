using System.Text.Json;
using System.Text.Json.Nodes;

namespace HaloDesk.Core.Ai;

/// <summary>
/// The OpenAI-compatible chat request behind Ask AI (<c>ai.ask</c>): endpoint check, built-in prompts, request body and answer
/// parsing. No network access here.
/// </summary>
public static class AiChat
{
    /// <summary>Largest selection sent, in characters.</summary>
    public const int MaxInputLength = 30_000;

    private const string SystemPrompt =
        "You are a senior software engineer and SQL Server expert helping a colleague. Answer in concise Markdown. " +
        "Put code in fenced blocks with a language. If something is unclear from the snippet alone, say what you assumed.";

    /// <summary>Built-in prompts by name (the <c>prompt</c> argument).</summary>
    public static IReadOnlyDictionary<string, (string Title, string Instruction)> Prompts { get; } =
        new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
        {
            ["explain"] = ("Explain", "Explain what this code does, step by step, and point out anything surprising or risky."),
            ["review"] = ("Review", "Review this code. List bugs, security risks and improvements, most important first, each with a short fix."),
            ["optimizeSql"] = ("Optimize SQL", "Optimize this T-SQL for SQL Server. Explain the likely bottlenecks, suggest indexes if they help, and give the rewritten query in a ```sql block. Keep the results identical."),
            ["comment"] = ("Add comments", "Return the same code with clear comments added where they help. Change nothing else. Reply with only the code block."),
        };

    /// <summary>Turns the <c>aiEndpoint</c> setting into the chat-completions URL.</summary>
    /// <param name="endpoint">A base such as <c>https://api.example.com/v1</c>, or the full <c>/chat/completions</c> URL.</param>
    /// <returns>The URL, or <see langword="null"/> if it is not https (http is allowed only for localhost).</returns>
    public static Uri? ChatUrl(string? endpoint)
    {
        if (!Uri.TryCreate(endpoint?.Trim(), UriKind.Absolute, out var uri)
            || !(uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback))
            || !string.IsNullOrEmpty(uri.UserInfo))
        {
            return null;
        }

        var path = uri.AbsolutePath.TrimEnd('/');
        return path.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? uri
            : new UriBuilder(uri) { Path = path + "/chat/completions", Query = uri.Query.TrimStart('?') }.Uri;
    }

    /// <summary>Builds the request body.</summary>
    /// <param name="model">Model name.</param>
    /// <param name="instruction">What to do with the code.</param>
    /// <param name="code">The selected code.</param>
    /// <param name="app">Process the code came from (e.g. <c>Ssms</c>), to hint the language; may be empty.</param>
    /// <returns>JSON.</returns>
    public static string BuildRequest(string model, string instruction, string code, string? app)
    {
        var where = string.IsNullOrWhiteSpace(app) ? string.Empty : $" It was selected in {app}.";
        var body = new JsonObject
        {
            ["model"] = model,
            ["temperature"] = 0.2,
            ["messages"] = new JsonArray
            {
                new JsonObject { ["role"] = "system", ["content"] = SystemPrompt },
                new JsonObject { ["role"] = "user", ["content"] = $"{instruction}{where}\n\n```\n{code}\n```" },
            },
        };
        return body.ToJsonString();
    }

    /// <summary>Reads the answer text from a chat-completions response.</summary>
    /// <param name="json">Response body.</param>
    /// <returns>The answer, or <see langword="null"/> if the response has none.</returns>
    public static string? ParseAnswer(string json)
    {
        try
        {
            if (JsonNode.Parse(json)?["choices"] is not JsonArray { Count: > 0 } choices)
            {
                return null;
            }

            var content = choices[0]?["message"]?["content"];
            return content is JsonValue value && value.TryGetValue<string>(out var text) && !string.IsNullOrWhiteSpace(text) ? text : null;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Reads an error message from an error response (<c>{"error": {"message": ...}}</c>), shortened for a toast.</summary>
    /// <param name="json">Response body.</param>
    /// <returns>The message, or <see langword="null"/>.</returns>
    public static string? ParseError(string json)
    {
        try
        {
            var message = JsonNode.Parse(json)?["error"] switch
            {
                JsonObject error => error["message"]?.GetValue<string>(),
                JsonValue value when value.TryGetValue<string>(out var text) => text,
                _ => null,
            };
            return message is null ? null : message.Length > 200 ? message[..200] + "…" : message;
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}
