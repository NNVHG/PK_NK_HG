using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

public static class PatientPhoneChangeRateLimits
{
    public const string Request = "PatientPhoneChangeRequest", Read = "PatientPhoneChangeRead", Confirm = "PatientPhoneChangeConfirm";

    public static void Configure(RateLimiterOptions options)
    {
        options.AddRejectedNoStore(request => request.Path.StartsWithSegments("/api/auth/patient-phone-change"));
        options.AddIpFixedWindowPolicy(Request, 10, 300);
        options.AddIpFixedWindowPolicy(Read, 30, 60);
        options.AddIpFixedWindowPolicy(Confirm, 10, 60);
    }
}
