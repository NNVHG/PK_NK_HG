using System.Net;
using Dental.Application.Features.MOD_AUTH;

namespace Dental.Api.Features.MOD_AUTH;

public sealed class LocalDevelopmentOtpAccess(
    IHostEnvironment environment, IConfiguration configuration, IHttpContextAccessor contextAccessor)
    : ILocalDevelopmentOtpAccess
{
    public bool IsAllowed
    {
        get
        {
            var context = contextAccessor.HttpContext;
            if (context is null || !environment.IsDevelopment()
                || !configuration.GetValue<bool>("DevelopmentOtp:Enabled"))
                return false;

            if (configuration.GetValue<bool>("DevelopmentOtp:AllowRemoteDemo"))
                return true;

            return !configuration.GetValue<bool>("ReverseProxy:TrustForwardedHeaders")
                && context.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]"
                && IsLoopback(context.Connection.RemoteIpAddress)
                && IsLoopback(context.Connection.LocalIpAddress)
                && !context.Request.Headers.ContainsKey("Forwarded")
                && !context.Request.Headers.ContainsKey("X-Forwarded-For")
                && !context.Request.Headers.ContainsKey("X-Forwarded-Host")
                && !context.Request.Headers.ContainsKey("X-Forwarded-Proto");
        }
    }

    private static bool IsLoopback(IPAddress? address) =>
        address is not null && IPAddress.IsLoopback(address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address);
}
