using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

public static class PatientActivationRateLimits
{
    public const string Request = "PatientActivationRequest", Verify = "PatientActivationVerify", Complete = "PatientActivationComplete";

    public static void Configure(RateLimiterOptions options)
    {
        options.AddRejectedNoStore(request => request.Path.StartsWithSegments("/api/auth/activation"));
        options.AddIpFixedWindowPolicy(Request, 10, 300);
        options.AddIpFixedWindowPolicy(Verify, 30, 60);
        options.AddIpFixedWindowPolicy(Complete, 10, 60);
    }
}
