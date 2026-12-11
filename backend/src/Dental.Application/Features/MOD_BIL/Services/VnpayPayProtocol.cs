using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Dental.Application.Features.MOD_BIL.Services;

internal static class VnpayPayProtocol
{
    public static string Checkout(string gateway, string returnUrl, string terminal, string secret,
        Guid reference, decimal amount, DateTimeOffset created, DateTimeOffset expires, IPAddress client, bool sandbox)
    {
        var fields = new Dictionary<string, string>
        {
            ["vnp_Version"] = "2.1.0", ["vnp_Command"] = "pay", ["vnp_TmnCode"] = terminal,
            ["vnp_Amount"] = (amount * 100).ToString("0", CultureInfo.InvariantCulture), ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = reference.ToString("N"), ["vnp_OrderType"] = "other", ["vnp_Locale"] = "vn",
            ["vnp_OrderInfo"] = sandbox ? "Thanh toan thu nghiem nha khoa" : "Thanh toan hoa don nha khoa",
            ["vnp_ReturnUrl"] = returnUrl,
            ["vnp_IpAddr"] = (client.IsIPv4MappedToIPv6 ? client.MapToIPv4() : client).ToString(),
            ["vnp_CreateDate"] = FormatTimestamp(created), ["vnp_ExpireDate"] = FormatTimestamp(expires)
        };
        // This sandbox merchant accepts QR from VNPAY's method picker but rejects it as a preset bank code.
        if (!sandbox) fields["vnp_BankCode"] = "VNPAYQR";
        var canonical = Encode(fields);
        return $"{gateway}?{canonical}&vnp_SecureHash={Convert.ToHexStringLower(Sign(secret, canonical))}";
    }

    public static bool IsSigned(IReadOnlyDictionary<string, string> fields, string terminal, string secret) =>
        fields.TryGetValue("vnp_SecureHash", out var signature) && Regex.IsMatch(signature, @"\A[0-9A-Fa-f]{128}\z") &&
        CryptographicOperations.FixedTimeEquals(Sign(secret, Encode(fields)), Convert.FromHexString(signature)) &&
        fields.GetValueOrDefault("vnp_TmnCode") == terminal;

    public static bool IsResultCode(string? code) => code is { Length: 2 } && code.All(char.IsAsciiDigit);
    public static bool IsTransactionNo(string? number) => number is { Length: >= 1 and <= 15 } &&
        number.All(char.IsAsciiDigit) && number.Any(digit => digit != '0');

    private static string FormatTimestamp(DateTimeOffset time) =>
        time.ToOffset(TimeSpan.FromHours(7)).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    private static byte[] Sign(string secret, string payload) =>
        HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(payload));

    private static string Encode(IEnumerable<KeyValuePair<string, string>> fields) =>
        string.Join('&', fields.Where(field => field.Key is not ("vnp_SecureHash" or "vnp_SecureHashType") &&
                !string.IsNullOrEmpty(field.Value))
            .OrderBy(field => field.Key, StringComparer.Ordinal)
            .Select(field => $"{WebUtility.UrlEncode(field.Key)}={WebUtility.UrlEncode(field.Value)}"));
}
