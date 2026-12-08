using System.Threading.RateLimiting;
using Dental.Api.Extensions;
using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

public static class RateLimitHelpers
{
    public const string DefaultRejectionCode = "AUTH_009";
    public const string DefaultRejectionMessage = "Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau.";

    public static void AddIpFixedWindowPolicy(
        this RateLimiterOptions options,
        string policyName,
        int permitLimit,
        int windowSeconds)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(policyName);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(permitLimit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(windowSeconds);

        options.AddPolicy(policyName, context =>
            RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                }));
    }

    public static void ConfigureDefaultJsonRejection(
        this RateLimiterOptions options,
        string code = DefaultRejectionCode,
        string message = DefaultRejectionMessage)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        ArgumentException.ThrowIfNullOrWhiteSpace(message);

        var payload = new ApiErrorResponse(code, message);
        var previous = options.OnRejected;

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = async (context, cancellationToken) =>
        {
            if (previous is not null)
                await previous(context, cancellationToken);

            if (context.HttpContext.Response.HasStarted)
                return;

            context.HttpContext.Response.ContentType = "application/json";
            await context.HttpContext.Response.WriteAsJsonAsync(payload, cancellationToken);
        };
    }

    public static void AddRejectedNoStore(
        this RateLimiterOptions options,
        Func<HttpRequest, bool> shouldApplyNoStore)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(shouldApplyNoStore);

        var previous = options.OnRejected;
        options.OnRejected = async (context, cancellationToken) =>
        {
            if (shouldApplyNoStore(context.HttpContext.Request))
                context.HttpContext.Response.Headers.CacheControl = "no-store";

            if (previous is not null)
                await previous(context, cancellationToken);
        };
    }
}
