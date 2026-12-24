using Maroon1.Functions.Auth;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions;

/// <summary>
/// Explicit OPTIONS routes so the Functions host maps preflight (catch-all {*path} is not routed).
/// </summary>
public class CorsFunction(IOptions<WebCorsOptions> cors)
{
    [Function("CorsAuthRegister")]
    public IActionResult AuthRegister(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "auth/register")] HttpRequest req) =>
        Preflight(req);

    [Function("CorsAuthLogin")]
    public IActionResult AuthLogin(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "auth/login")] HttpRequest req) =>
        Preflight(req);

    [Function("CorsChatMessages")]
    public IActionResult ChatMessages(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "chat/messages")] HttpRequest req) =>
        Preflight(req);

    [Function("CorsChatAgents")]
    public IActionResult ChatAgents(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "chat/agents")] HttpRequest req) =>
        Preflight(req);

    [Function("CorsChatActiveAgent")]
    public IActionResult ChatActiveAgent(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "chat/active-agent")] HttpRequest req) =>
        Preflight(req);

    [Function("CorsAgentTest")]
    public IActionResult AgentTest(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "agent/test")] HttpRequest req) =>
        Preflight(req);

    private IActionResult Preflight(HttpRequest req)
    {
        var origin = req.Headers.Origin.ToString();
        if (cors.Value.IsAllowedOrigin(origin))
        {
            WebCorsHeaders.Apply(req.HttpContext.Response.Headers, origin);
        }

        return new NoContentResult();
    }
}
