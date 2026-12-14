using Microsoft.AspNetCore.Http;

namespace Maroon1.Functions.Auth;

public static class WebCorsHeaders
{
    public const string AllowedMethods = "GET, POST, OPTIONS";
    public const string AllowedHeaders = "Authorization, Content-Type, Accept, X-Correlation-Id";
    public const string MaxAgeSeconds = "86400";

    public static void Apply(IHeaderDictionary headers, string origin)
    {
        headers["Access-Control-Allow-Origin"] = origin;
        headers["Access-Control-Allow-Methods"] = AllowedMethods;
        headers["Access-Control-Allow-Headers"] = AllowedHeaders;
        headers["Access-Control-Max-Age"] = MaxAgeSeconds;
        headers["Vary"] = "Origin";
    }
}
