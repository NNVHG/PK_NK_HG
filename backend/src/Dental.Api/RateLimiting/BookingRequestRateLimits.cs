using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.RateLimiting;

public static class BookingRequestRateLimits
{
    public const string Read = "BookingRequestRead", Submit = "BookingRequestSubmit";

    public static void Configure(RateLimiterOptions options)
    {
        options.AddIpFixedWindowPolicy(Read, 120, 60);
        options.AddIpFixedWindowPolicy(Submit, 30, 60);
    }
}
