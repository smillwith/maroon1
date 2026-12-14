using Microsoft.AspNetCore.Http;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions.Auth;

public sealed class WebCorsMiddleware(IOptions<WebCorsOptions> options) : IFunctionsWorkerMiddleware
{
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        var http = context.GetHttpContext();
        if (http is null)
        {
            await next(context);
            return;
        }

        var origin = http.Request.Headers.Origin.ToString();
        if (options.Value.IsAllowedOrigin(origin))
        {
            WebCorsHeaders.Apply(http.Response.Headers, origin);
        }

        if (HttpMethods.IsOptions(http.Request.Method))
        {
            http.Response.StatusCode = StatusCodes.Status204NoContent;
            return;
        }

        await next(context);
    }
}
