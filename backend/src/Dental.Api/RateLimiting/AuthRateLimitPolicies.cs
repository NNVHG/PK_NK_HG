using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

public static class AuthRateLimitPolicies
{
    public const string Login = "AuthLogin";
    public const string Register = "AuthRegister";
    public const string RecoveryRequest = "AuthRecoveryRequest";
    public const string RecoveryReset = "AuthRecoveryReset";

    public static void Configure(RateLimiterOptions options, IConfiguration configuration)
    {
        options.ConfigureDefaultJsonRejection();

        // [CẦN XÁC NHẬN] Sau reverse proxy, RemoteIpAddress có thể là IP proxy; không cấu hình forwarded headers ở đây.
        AddIpPolicy(options, configuration, RecoveryRequest, "RateLimiting:Auth:RecoveryRequest:PermitLimit", "RateLimiting:Auth:RecoveryRequest:WindowSeconds", 5);
        AddIpPolicy(options, configuration, RecoveryReset, "RateLimiting:Auth:RecoveryReset:PermitLimit", "RateLimiting:Auth:RecoveryReset:WindowSeconds", 10);
        AddIpPolicy(
            options,
            configuration,
            Login,
            "RateLimiting:Auth:Login:PermitLimit",
            "RateLimiting:Auth:Login:WindowSeconds",
            permitLimitDefault: 10);
        AddIpPolicy(
            options,
            configuration,
            Register,
            "RateLimiting:Auth:Register:PermitLimit",
            "RateLimiting:Auth:Register:WindowSeconds",
            permitLimitDefault: 5);
    }

    private static void AddIpPolicy(
        RateLimiterOptions options,
        IConfiguration configuration,
        string policyName,
        string permitLimitKey,
        string windowSecondsKey,
        int permitLimitDefault)
    {
        var permitLimit = configuration.GetValue(permitLimitKey, permitLimitDefault);
        var windowSeconds = configuration.GetValue(windowSecondsKey, 60);

        options.AddIpFixedWindowPolicy(policyName, permitLimit, windowSeconds);
    }
}
