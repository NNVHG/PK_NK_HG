using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;

namespace Dental.Infrastructure.Services;

internal sealed class TwilioSmsSender(HttpClient client, IConfiguration configuration)
{
    private string From => configuration["From"]?.Trim() ?? "";
    private string AccountSid => configuration["AccountSid"]?.Trim() ?? "";
    private string AuthToken => configuration["AuthToken"]?.Trim() ?? "";
    private static bool IsPhoneSender(string sender) => Regex.IsMatch(sender, @"\A\+[1-9][0-9]{7,14}\z");

    public bool IsConfigured => configuration.GetValue<bool>("Enabled") &&
        Regex.IsMatch(AccountSid, @"\AAC[0-9a-fA-F]{32}\z") && AuthToken.Length >= 32 &&
        (IsPhoneSender(From) || Regex.IsMatch(From, @"\A(?=[A-Za-z0-9 ]*[A-Za-z])[A-Za-z0-9 ]{1,11}\z"));

    public async Task<bool> SendAsync(string phone, string message, CancellationToken ct)
    {
        if (!IsConfigured) return false;
        var sender = From;
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"https://api.twilio.com/2010-04-01/Accounts/{AccountSid}/Messages.json");
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic",
            Convert.ToBase64String(Encoding.ASCII.GetBytes($"{AccountSid}:{AuthToken}")));
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["To"] = "+84" + phone[1..],
            ["From"] = sender,
            ["Body"] = IsPhoneSender(sender) ? message : $"[{sender}] {message}"
        });
        try
        {
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException) { return false; }
        catch (OperationCanceledException) { return false; }
    }
}
