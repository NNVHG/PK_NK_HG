using Dental.Application.Features.MOD_AUTH;
using Microsoft.Extensions.Configuration;

namespace Dental.Infrastructure.Services;

public sealed class PatientActivationSms(HttpClient client, IConfiguration configuration) : IPatientActivationSms
{
    private readonly TwilioSmsSender sender = new(client, configuration.GetSection("PatientActivation:Sms"));

    public bool IsConfigured => sender.IsConfigured;

    public Task<bool> SendAsync(string phone, string code, CancellationToken ct) =>
        sender.SendAsync(phone, $"Ma xac minh kich hoat lan dau tai khoan phong kham: {code}. Hieu luc 5 phut. Khong chia se ma.", ct);
}
