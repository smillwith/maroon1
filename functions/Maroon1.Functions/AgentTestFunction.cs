using System.Text.Json;
using Maroon1.Agent;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Maroon1.Functions;

public class AgentTestFunction(
    IAgentConversationClient agentClient,
    ILogger<AgentTestFunction> logger)
{
    [Function("AgentTest")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "agent/test")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var question = await ReadQuestionAsync(req, cancellationToken);
        if (string.IsNullOrWhiteSpace(question))
        {
            return new BadRequestObjectResult(new
            {
                error = "missing_question",
                message = "POST a JSON body with a question field, e.g. {\"question\":\"Hello\"}.",
            });
        }

        if (!agentClient.IsConfigured)
        {
            return new ObjectResult(new
            {
                error = "agent_not_configured",
                message = "Set Agent:ProjectEndpoint and Agent:AgentName in App Configuration (replace TBD placeholders).",
            })
            {
                StatusCode = StatusCodes.Status503ServiceUnavailable,
            };
        }

        try
        {
            var result = await agentClient.AskAsync(question, cancellationToken);
            return new OkObjectResult(new
            {
                answer = result.Answer,
                conversationId = result.ConversationId,
                responseId = result.ResponseId,
                responseStatus = result.ResponseStatus,
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Agent test call failed for question length {Length}", question.Length);
            return new ObjectResult(new
            {
                error = "agent_call_failed",
                message = ex.Message,
            })
            {
                StatusCode = StatusCodes.Status502BadGateway,
            };
        }
    }

    private static async Task<string?> ReadQuestionAsync(HttpRequest req, CancellationToken cancellationToken)
    {
        req.EnableBuffering();
        using var reader = new StreamReader(req.Body, leaveOpen: true);
        var body = await reader.ReadToEndAsync(cancellationToken);
        req.Body.Position = 0;

        if (string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("question", out var questionProp)
                && questionProp.ValueKind == JsonValueKind.String)
            {
                return questionProp.GetString();
            }
        }
        catch (JsonException)
        {
            return body.Trim();
        }

        return null;
    }
}