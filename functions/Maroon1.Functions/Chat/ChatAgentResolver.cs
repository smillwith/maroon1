using Maroon1.Functions.Auth;
using Maroon1.Persistence;
using Microsoft.AspNetCore.Mvc;

namespace Maroon1.Functions.Chat;

internal static class ChatAgentResolver
{
    public static string? ResolveId(string? fromRequest, Subscriber subscriber) =>
        !string.IsNullOrWhiteSpace(fromRequest)
            ? fromRequest.Trim()
            : subscriber.LastChatAgentId;

    public static async Task<(ChatAgent? Agent, IActionResult? Error)> ValidateActiveAsync(
        IChatAgentRepository chatAgents,
        string chatAgentId,
        CancellationToken cancellationToken)
    {
        var agent = await chatAgents.GetByIdAsync(chatAgentId, cancellationToken);
        if (agent is null || !agent.IsActive)
        {
            return (null, new BadRequestObjectResult(new AuthErrorResponse
            {
                Error = "invalid_agent",
                Message = "Choose a valid chat agent.",
            }));
        }

        return (agent, null);
    }
}