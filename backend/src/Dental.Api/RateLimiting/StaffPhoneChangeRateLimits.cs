using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

public static class StaffPhoneChangeRateLimits
{
    public const string Request = "StaffPhoneChangeRequest", Read = "StaffPhoneChangeRead", Confirm = "StaffPhoneChangeConfirm";

    public static void Configure(RateLimiterOptions options)
    {
        options.AddRejectedNoStore(request =>
            request.Path.StartsWithSegments("/api/auth/staff-phone-change")
            || request.Path.Value?.EndsWith("/phone-change") == true);
        options.AddIpFixedWindowPolicy(Request, 10, 300);
        options.AddIpFixedWindowPolicy(Read, 30, 60);
        options.AddIpFixedWindowPolicy(Confirm, 10, 60);
    }
}
