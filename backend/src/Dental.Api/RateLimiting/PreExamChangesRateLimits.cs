using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

/// <summary>
/// Giới hạn số yêu cầu chờ cập nhật tiền khám đồng thời theo người dùng (SEC-006).
/// </summary>
public static class PreExamChangesRateLimits
{
    public const string Policy = "MOD_PAT_PreExamChanges";
    public const string PermitLimitConfigKey = "RateLimiting:PreExamChanges:PermitLimit";
    public const int DefaultPermitLimit = 3;

    public static string ResolvePartitionKey(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub");

            if (!string.IsNullOrWhiteSpace(userId))
            {
                return $"user:{userId.Trim()}";
            }
        }

        return $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }

    public static void Configure(RateLimiterOptions options, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configuration);

        var permitLimit = configuration.GetValue(PermitLimitConfigKey, DefaultPermitLimit);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(permitLimit);

        options.AddRejectedNoStore(request =>
            request.Path.Value?.EndsWith("/pre-exam/changes", StringComparison.OrdinalIgnoreCase) == true);

        options.AddPolicy(Policy, context =>
            RateLimitPartition.GetConcurrencyLimiter(
                ResolvePartitionKey(context),
                _ => new ConcurrencyLimiterOptions
                {
                    PermitLimit = permitLimit,
                    QueueLimit = 0
                }));
    }
}
