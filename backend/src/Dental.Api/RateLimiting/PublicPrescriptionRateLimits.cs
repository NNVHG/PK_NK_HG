using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

public static class PublicPrescriptionRateLimits
{
    public const string Policy = "PublicPrescriptionLookup";
    public const string VerifyPolicy = "PublicPrescriptionVerify";
    public const string VerifyPermitLimitConfigKey = "RateLimiting:PublicPrescription:VerifyPermitLimit";
    public const string VerifyWindowSecondsConfigKey = "RateLimiting:PublicPrescription:VerifyWindowSeconds";
    public const int DefaultLookupPermitLimit = 30;
    public const int DefaultVerifyPermitLimit = 10;
    public const int DefaultWindowSeconds = 60;

    public static string ResolveClientIp(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var ip = context.Connection.RemoteIpAddress;
        if (ip is null) return "unknown";
        if (ip.IsIPv4MappedToIPv6) ip = ip.MapToIPv4();
        return ip.ToString();
    }

    public static void Configure(RateLimiterOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ConfigureCore(options, DefaultVerifyPermitLimit, DefaultWindowSeconds);
    }

    public static void Configure(RateLimiterOptions options, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configuration);

        var verifyPermitLimit = configuration.GetValue(VerifyPermitLimitConfigKey, DefaultVerifyPermitLimit);
        var verifyWindowSeconds = configuration.GetValue(VerifyWindowSecondsConfigKey, DefaultWindowSeconds);
        ConfigureCore(options, verifyPermitLimit, verifyWindowSeconds);
    }

    private static void ConfigureCore(RateLimiterOptions options, int verifyPermitLimit, int verifyWindowSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(verifyPermitLimit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(verifyWindowSeconds);

        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.AddRejectedNoStore(request =>
            request.Path.StartsWithSegments("/api/public/prescriptions", StringComparison.OrdinalIgnoreCase));

        AddFixedIpPolicy(options, Policy, DefaultLookupPermitLimit, DefaultWindowSeconds);
        AddFixedIpPolicy(options, VerifyPolicy, verifyPermitLimit, verifyWindowSeconds);
    }

    private static void AddFixedIpPolicy(RateLimiterOptions options, string policyName, int permitLimit, int windowSeconds) =>
        options.AddPolicy(policyName, context =>
        {
            context.Response.Headers.CacheControl = "no-store";
            return RateLimitPartition.GetFixedWindowLimiter(
                ResolveClientIp(context),
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = TimeSpan.FromSeconds(windowSeconds),
                    QueueLimit = 0,
                    AutoReplenishment = true,
                });
        });
}
