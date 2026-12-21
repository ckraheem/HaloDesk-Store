using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using HaloDesk.Core.Actions;
using HaloDesk.Core.Ai;
using HaloDesk.Core.Config;
using HaloDesk.Core.Input;
using HaloDesk.Core.Notifications;
using HaloDesk.Core.Platform;
using HaloDesk.Core.Viewing;
using Microsoft.Extensions.Logging;

namespace HaloDesk.Actions.Ai;

/// <summary>
/// <c>ai.ask</c>: copies the selected code, sends it to the OpenAI-compatible endpoint in Settings and shows the answer in the
/// viewer. Args: <c>prompt</c> = <c>explain</c> (default), <c>review</c>, <c>optimizeSql</c> or <c>comment</c>, or
/// <c>instruction</c> = your own; <c>source</c> = <c>clipboard</c> to send the clipboard instead of the selection.
/// Sending code to an outside service is a side effect: the first request to an endpoint asks first (AGENTS.md §7). The code,
/// the key and the answer are never logged.
/// </summary>
public sealed partial class AskAiAction : IConfirmableAction
{
    /// <summary>Name of the DPAPI-protected API key in <see cref="ISecretStore"/>.</summary>
    public const string KeyName = "ai-key";

    private const string SetupHint = "Set up Ask AI in Settings → Integrations (endpoint, model and key).";
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(120);

    private static readonly HttpClient Http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) })
    {
        Timeout = Timeout.InfiniteTimeSpan,
    };

    private readonly IConfigStore _config;
    private readonly ISecretStore _secrets;
    private readonly IClipboardService _clipboard;
    private readonly IInputSimulator _input;
    private readonly IToastService _toast;
    private readonly IContentViewer? _viewer;
    private readonly ILogger<AskAiAction> _logger;

    /// <summary>Initializes a new instance of the <see cref="AskAiAction"/> class.</summary>
    /// <param name="config">Settings (endpoint, model, accepted endpoint).</param>
    /// <param name="secrets">Where the API key is kept.</param>
    /// <param name="clipboard">Clipboard.</param>
    /// <param name="input">Keyboard input (to copy the selection).</param>
    /// <param name="toast">Progress toast.</param>
    /// <param name="logger">Logger (never given code, keys or answers).</param>
    /// <param name="viewer">Viewer for the answer; without one the answer goes to the clipboard.</param>
    public AskAiAction(IConfigStore config, ISecretStore secrets, IClipboardService clipboard, IInputSimulator input, IToastService toast, ILogger<AskAiAction> logger, IContentViewer? viewer = null)
    {
        _config = config;
        _secrets = secrets;
        _clipboard = clipboard;
        _input = input;
        _toast = toast;
        _logger = logger;
        _viewer = viewer;
    }

    /// <inheritdoc />
    public string Id => "ai.ask";

    /// <inheritdoc />
    public string Title => "Ask AI";

    /// <inheritdoc />
    public string Icon => "";

    /// <inheritdoc />
    public bool RequiresConfirmation => true;

    /// <inheritdoc />
    public bool CanExecute(ActionContext context) => true;

    /// <inheritdoc />
    public bool NeedsConfirmation(IReadOnlyDictionary<string, string> args)
    {
        var endpoint = _config.Settings.AiEndpoint.Trim();
        return endpoint.Length > 0 && !string.Equals(_config.Settings.AiAcceptedEndpoint, endpoint, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    public ConfirmationPrompt Describe(ActionContext context, IReadOnlyDictionary<string, string> args)
    {
        var url = AiChat.ChatUrl(_config.Settings.AiEndpoint);
        return new ConfirmationPrompt(
            $"Send the selected code to {url?.Host ?? "the AI service"}?",
            $"{url}\nModel: {_config.Settings.AiModel}\nHaloDesk asks once for each service.");
    }

    /// <inheritdoc />
    public async Task<ActionResult> ExecuteAsync(ActionContext context, IReadOnlyDictionary<string, string> args, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(args);
        try
        {
            var settings = _config.Settings;
            var url = AiChat.ChatUrl(settings.AiEndpoint);
            var model = settings.AiModel.Trim();
            var key = _secrets.Read(KeyName);
            if (url is null || model.Length == 0 || string.IsNullOrEmpty(key))
            {
                return ActionResult.Fail(SetupHint);
            }

            var (title, instruction) = ResolvePrompt(args);
            if (instruction is null)
            {
                return ActionResult.Fail($"Unknown prompt \"{ActionArgs.Get(args, "prompt")}\". Use explain, review, optimizeSql or comment, or set \"instruction\".");
            }

            var fromClipboard = string.Equals(ActionArgs.Get(args, "source"), "clipboard", StringComparison.OrdinalIgnoreCase);
            var code = fromClipboard
                ? await _clipboard.GetTextAsync(ct).ConfigureAwait(false)
                : await SelectionCopy.CopySelectionAsync(_clipboard, _input, ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(code))
            {
                return ActionResult.Fail("Select some code first.");
            }

            if (code.Length > AiChat.MaxInputLength)
            {
                return ActionResult.Fail($"The selection is too long ({code.Length:N0} characters; up to {AiChat.MaxInputLength:N0}).");
            }

            RememberAcceptedEndpoint(settings);
            var answer = await AskAsync(url, key, model, title, AiChat.BuildRequest(model, instruction, code, context.ForegroundProcessName), ct).ConfigureAwait(false);
            if (answer.Error is not null)
            {
                return ActionResult.Fail(answer.Error);
            }

            if (answer.Text is null)
            {
                return ActionResult.Ok; // cancelled
            }

            if (_viewer is not null && await _viewer.ShowAsync(new ViewerContent($"{title} · {model}", answer.Text, ContentKind.Markdown), ct).ConfigureAwait(false) is null)
            {
                return ActionResult.Ok;
            }

            return await _clipboard.SetTextAsync(answer.Text, ct).ConfigureAwait(false)
                ? new ActionResult(true, $"{title}: the answer is on the clipboard")
                : ActionResult.Fail("The answer arrived, but the clipboard is busy.");
        }
        catch (OperationCanceledException)
        {
            return ActionResult.Ok;
        }
#pragma warning disable CA1031 // Actions report failures as results, never as exceptions (AGENTS.md §8).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return ActionResult.Fail($"Ask AI failed: {ex.GetType().Name}.");
        }
    }

    private static (string Title, string? Instruction) ResolvePrompt(IReadOnlyDictionary<string, string> args)
    {
        if (ActionArgs.Get(args, "instruction") is { } custom)
        {
            return (ActionArgs.Get(args, "title") ?? "Ask AI", custom);
        }

        var name = ActionArgs.Get(args, "prompt") ?? "explain";
        return AiChat.Prompts.TryGetValue(name, out var prompt) ? prompt : (name, null);
    }

    private void RememberAcceptedEndpoint(AppSettings settings)
    {
        var endpoint = settings.AiEndpoint.Trim();
        if (!string.Equals(settings.AiAcceptedEndpoint, endpoint, StringComparison.Ordinal))
        {
            _config.SaveSettings(settings with { AiAcceptedEndpoint = endpoint });
        }
    }

    private async Task<(string? Text, string? Error)> AskAsync(Uri url, string key, string model, string title, string body, CancellationToken ct)
    {
        using var progress = _toast.StartProgress($"{title}: asking {model}", 1);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct, progress.Cancellation);
        timeout.CancelAfter(RequestTimeout);
        var watch = Stopwatch.StartNew();
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, url)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            };
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using var response = await Http.SendAsync(request, timeout.Token).ConfigureAwait(false);
            var json = await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
            LogCompleted(_logger, (int)response.StatusCode, watch.ElapsedMilliseconds);
            if (!response.IsSuccessStatusCode)
            {
                var detail = AiChat.ParseError(json);
                return (null, response.StatusCode switch
                {
                    HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => "The AI service refused the key. Check it in Settings → Integrations.",
                    HttpStatusCode.NotFound => "The AI endpoint or model was not found. Check them in Settings → Integrations.",
                    HttpStatusCode.TooManyRequests => "The AI service is busy or over its quota. Try again later.",
                    _ => $"The AI service answered {(int)response.StatusCode}{(detail is null ? "." : $": {detail}")}",
                });
            }

            var answer = AiChat.ParseAnswer(json);
            return answer is null ? (null, "The AI service sent an empty answer.") : (answer, null);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && !progress.Cancellation.IsCancellationRequested)
        {
            return (null, $"The AI service did not answer within {RequestTimeout.TotalSeconds:0} seconds.");
        }
        catch (OperationCanceledException)
        {
            return (null, null);
        }
        catch (HttpRequestException ex)
        {
            LogFailed(_logger, ex.HttpRequestError);
            return (null, $"Could not reach the AI service ({ex.HttpRequestError}).");
        }
        finally
        {
            progress.Close();
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Ask AI request finished: HTTP {Status} in {Milliseconds} ms")]
    private static partial void LogCompleted(ILogger logger, int status, long milliseconds);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ask AI request failed: {Error}")]
    private static partial void LogFailed(ILogger logger, HttpRequestError error);
}
