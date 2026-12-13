using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maroon1.Agent;

public sealed class FoundryAgentConversationClient(
    HttpClient httpClient,
    IOptions<AgentOptions> options,
    ILogger<FoundryAgentConversationClient> logger) : IAgentConversationClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly AgentOptions _options = options.Value;
    private readonly DefaultAzureCredential _credential = new();

    public bool IsConfigured => _options.IsConfigured;

    public async Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Agent integration is not configured. Set Agent:ServiceHost and Agent:AgentId (replace TBD placeholders).");
        }

        if (string.IsNullOrWhiteSpace(question))
        {
            throw new ArgumentException("Question is required.", nameof(question));
        }

        var run = await CreateThreadAndRunAsync(question.Trim(), cancellationToken);
        var conversationId = run.ThreadId
            ?? throw new InvalidOperationException("Foundry run response did not include a thread id.");

        run = await WaitForRunAsync(conversationId, run.Id, cancellationToken);
        if (!string.Equals(run.Status, "completed", StringComparison.OrdinalIgnoreCase))
        {
            var detail = run.ErrorDetail is null ? run.Status : $"{run.Status}: {run.ErrorDetail}";
            throw new InvalidOperationException($"Foundry agent run did not complete successfully ({detail}).");
        }

        var answer = await GetLatestAssistantAnswerAsync(conversationId, cancellationToken);
        return new AgentConversationResult(answer, conversationId, run.Id, run.Status);
    }

    private async Task<RunState> CreateThreadAndRunAsync(string question, CancellationToken cancellationToken)
    {
        var payload = new Dictionary<string, object?>
        {
            ["assistant_id"] = _options.AgentId,
            ["thread"] = new Dictionary<string, object?>
            {
                ["messages"] = new object[]
                {
                    new Dictionary<string, object?>
                    {
                        ["role"] = "user",
                        ["content"] = question,
                    },
                },
            },
        };

        if (_options.HasModelOverride)
        {
            payload["model"] = _options.Model;
        }

        if (_options.HasInstructionsOverride)
        {
            payload["instructions"] = _options.Instructions;
        }

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{_options.ServiceHost.TrimEnd('/')}/threads/runs");
        await ApplyAuthAsync(request, cancellationToken);
        request.Headers.TryAddWithoutValidation("OpenAI-Beta", "assistants=v2");
        request.Content = JsonContent.Create(payload, options: JsonOptions);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Foundry threads/runs failed. Status={StatusCode} Body={Body}",
                (int)response.StatusCode,
                body);
            throw new InvalidOperationException(
                $"Foundry threads/runs returned {(int)response.StatusCode}.");
        }

        return ParseRunState(body);
    }

    private async Task<RunState> WaitForRunAsync(
        string conversationId,
        string runId,
        CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(_options.TimeoutSeconds);
        RunState latest;

        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            latest = await GetRunAsync(conversationId, runId, cancellationToken);
            if (IsTerminal(latest.Status))
            {
                return latest;
            }

            await Task.Delay(_options.PollIntervalMilliseconds, cancellationToken);
        }

        throw new TimeoutException(
            $"Foundry agent run {runId} did not finish within {_options.TimeoutSeconds} seconds.");
    }

    private async Task<RunState> GetRunAsync(
        string conversationId,
        string runId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_options.ServiceHost.TrimEnd('/')}/threads/{conversationId}/runs/{runId}");
        await ApplyAuthAsync(request, cancellationToken);
        request.Headers.TryAddWithoutValidation("OpenAI-Beta", "assistants=v2");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Foundry run status failed. Status={StatusCode} Body={Body}",
                (int)response.StatusCode,
                body);
            throw new InvalidOperationException(
                $"Foundry run status returned {(int)response.StatusCode}.");
        }

        return ParseRunState(body);
    }

    private static RunState ParseRunState(string body)
    {
        using var doc = JsonDocument.Parse(body);
        var root = doc.RootElement;
        var id = root.TryGetProperty("id", out var idNode) ? idNode.GetString() ?? "" : "";
        string? threadId = root.TryGetProperty("thread_id", out var threadNode) ? threadNode.GetString() : null;
        var status = root.TryGetProperty("status", out var statusNode) ? statusNode.GetString() ?? "" : "";
        string? errorDetail = null;
        if (root.TryGetProperty("last_error", out var errorNode) && errorNode.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
        {
            errorDetail = errorNode.GetRawText();
        }

        if (string.IsNullOrEmpty(id))
        {
            throw new InvalidOperationException("Foundry run response did not include an id.");
        }

        return new RunState(id, threadId, status, errorDetail);
    }

    private async Task<string> GetLatestAssistantAnswerAsync(
        string conversationId,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"{_options.ServiceHost.TrimEnd('/')}/threads/{conversationId}/messages?order=desc&limit=20");
        await ApplyAuthAsync(request, cancellationToken);
        request.Headers.TryAddWithoutValidation("OpenAI-Beta", "assistants=v2");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Foundry list messages failed. Status={StatusCode} Body={Body}",
                (int)response.StatusCode,
                body);
            throw new InvalidOperationException(
                $"Foundry list messages returned {(int)response.StatusCode}.");
        }

        using var doc = JsonDocument.Parse(body);
        if (!doc.RootElement.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidOperationException("Foundry list messages response did not contain data.");
        }

        foreach (var message in data.EnumerateArray())
        {
            if (!message.TryGetProperty("role", out var role)
                || !string.Equals(role.GetString(), "assistant", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var text = ExtractTextContent(message);
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        throw new InvalidOperationException("Foundry thread did not contain an assistant answer.");
    }

    private static string? ExtractTextContent(JsonElement message)
    {
        if (!message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var part in content.EnumerateArray())
        {
            if (part.TryGetProperty("type", out var type)
                && string.Equals(type.GetString(), "text", StringComparison.OrdinalIgnoreCase)
                && part.TryGetProperty("text", out var textNode))
            {
                if (textNode.ValueKind == JsonValueKind.Object
                    && textNode.TryGetProperty("value", out var value)
                    && value.ValueKind == JsonValueKind.String)
                {
                    return value.GetString();
                }

                if (textNode.ValueKind == JsonValueKind.String)
                {
                    return textNode.GetString();
                }
            }
        }

        return null;
    }

    private async Task ApplyAuthAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(_options.ApiKey))
        {
            request.Headers.Add("api-key", _options.ApiKey);
            return;
        }

        var token = await _credential.GetTokenAsync(
            new TokenRequestContext(["https://cognitiveservices.azure.com/.default"]),
            cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
    }

    private static bool IsTerminal(string? status) =>
        status is "completed" or "failed" or "cancelled" or "expired";

    private sealed record RunState(string Id, string? ThreadId, string Status, string? ErrorDetail);
}