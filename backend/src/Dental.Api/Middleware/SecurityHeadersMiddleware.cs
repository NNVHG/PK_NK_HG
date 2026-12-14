namespace Dental.Api.Middleware;

/// <summary>
/// Middleware bổ sung các HTTP Security Headers và Content-Security-Policy (SEC-004)
/// cho phản hồi từ ASP.NET Core Web API.
/// </summary>
public class SecurityHeadersMiddleware
{
    public const string DefaultApiCsp =
        "default-src 'none'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'";

    public const string SwaggerDevelopmentCsp =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; " +
        "img-src 'self' data:; font-src 'self' data:; connect-src 'self'; frame-ancestors 'none'; " +
        "object-src 'none'; base-uri 'self'";

    private readonly RequestDelegate _next;
    private readonly IHostEnvironment _env;

    public SecurityHeadersMiddleware(RequestDelegate next, IHostEnvironment env)
    {
        _next = next;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ApplyHeaders(context, _env);
        await _next(context);
    }

    public static void ApplyHeaders(HttpContext context, IHostEnvironment env)
    {
        var headers = context.Response.Headers;

        headers.Remove("Server");
        headers.Remove("X-Powered-By");

        headers["X-Content-Type-Options"] = "nosniff";
        headers["X-Frame-Options"] = "DENY";
        headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

        var isSwaggerInDev = env.IsDevelopment()
            && context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);

        headers["Content-Security-Policy"] = isSwaggerInDev
            ? SwaggerDevelopmentCsp
            : DefaultApiCsp;

        if (context.Request.IsHttps && !IsLoopbackHost(context.Request.Host.Host))
        {
            headers["Strict-Transport-Security"] = "max-age=31536000; includeSubDomains";
        }
    }

    private static bool IsLoopbackHost(string? host)
    {
        if (string.IsNullOrWhiteSpace(host))
            return false;

        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "127.0.0.1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "::1", StringComparison.OrdinalIgnoreCase)
            || string.Equals(host, "[::1]", StringComparison.OrdinalIgnoreCase);
    }
}
