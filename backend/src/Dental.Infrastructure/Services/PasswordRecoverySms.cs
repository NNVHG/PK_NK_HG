using Dental.Application.Features.MOD_AUTH;
using Microsoft.Extensions.Configuration;

namespace Dental.Infrastructure.Services;

public sealed class PasswordRecoverySms(HttpClient client, IConfiguration configuration) : IPasswordRecoverySms
{
    private readonly TwilioSmsSender sender = new(client, configuration.GetSection("PasswordRecovery:Sms"));

    public bool IsConfigured => sender.IsConfigured;

    public Task<bool> SendAsync(string phone, string code, CancellationToken ct) =>
        sender.SendAsync(phone, $"Ma khoi phuc mat khau phong kham: {code}. Hieu luc 5 phut. Khong chia se ma nay.", ct);
}
