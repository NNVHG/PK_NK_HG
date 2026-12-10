using Dental.Application.Features.Staff;
using Microsoft.Extensions.Configuration;

namespace Dental.Infrastructure.Services;

public sealed class StaffPhoneChangeSms(HttpClient client, IConfiguration configuration) : IStaffPhoneChangeSms
{
    private readonly TwilioSmsSender sender = new(client, configuration.GetSection("PatientActivation:Sms"));

    public bool IsConfigured => sender.IsConfigured;

    public Task<bool> SendAsync(string phone, string code, CancellationToken ct) =>
        sender.SendAsync(phone, $"Ma xac minh DOI SO DIEN THOAI dang nhap phong kham: {code}. Hieu luc 5 phut. Khong chia se ma.", ct);
}
