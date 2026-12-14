using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Maroon1.Functions;

/// <summary>
/// Maps OPTIONS so the Functions host does not 404 CORS preflight before worker middleware runs.
/// Headers are applied by <see cref="Auth.WebCorsMiddleware"/>.
/// </summary>
public class CorsFunction
{
    [Function("CorsOptions")]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "options", Route = "{*path}")] HttpRequest req)
    {
        return new NoContentResult();
    }
}
