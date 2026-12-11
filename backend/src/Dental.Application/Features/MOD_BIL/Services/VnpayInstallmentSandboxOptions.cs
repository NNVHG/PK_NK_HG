using System.Text.RegularExpressions;

namespace Dental.Application.Features.MOD_BIL.Services;

public sealed class VnpayInstallmentSandboxOptions
{
    public bool Enabled { get; set; }
    public string TerminalCode { get; set; } = "";
    public string HashSecret { get; set; } = "";
    public string ClientId { get; set; } = "";
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string ClientSecret { get; set; } = "";
    public string BaseUrl { get; set; } = "https://sandbox.vnpayment.vn/isp-svc/";
    public string ReturnUrl { get; set; } = "http://localhost:5173/management/invoices/vnpay-installment-result";
    public string CancelUrl { get; set; } = "http://localhost:5173/management/invoices/vnpay-installment-cancel";
    public string CallbackAmount { get; set; } = "";
    public VnpayInstallmentTestCustomer TestCustomer { get; set; } = new();

    public bool IsConfigured => Enabled &&
        Regex.IsMatch(TerminalCode, @"\A[A-Za-z0-9]{8}\z") && Valid(HashSecret, 16, 256) &&
        Valid(ClientId, 1, 20) && Valid(Username, 1, 50) && Valid(Password, 8, 256) &&
        (ClientSecret.Length == 0 || Valid(ClientSecret, 1, 256)) &&
        CleanUrl(BaseUrl) is { Scheme: "https", IsDefaultPort: true, AbsolutePath: "/isp-svc/" } gateway &&
        gateway.Host is "sandbox.vnpayment.vn" or "sandbox.vnpaytest.vn" &&
        ValidReturn(ReturnUrl, "/management/invoices/vnpay-installment-result") &&
        ValidReturn(CancelUrl, "/management/invoices/vnpay-installment-cancel") &&
        CallbackAmount is "Principal" or "Total" &&
        Valid(TestCustomer.Forename, 1, 100) && Valid(TestCustomer.Surname, 1, 100) &&
        Regex.IsMatch(TestCustomer.Mobile, @"\A[0-9]{10,20}\z") &&
        Valid(TestCustomer.Email, 1, 255) && TestCustomer.Email.Contains('@') &&
        Valid(TestCustomer.Address, 1, 255) && Valid(TestCustomer.City, 1, 255) &&
        Regex.IsMatch(TestCustomer.Country, @"\A[A-Z]{2}\z");

    internal Uri Endpoint(string path) => new(new Uri(BaseUrl), path);

    private static bool Valid(string value, int min, int max) =>
        value.Length >= min && value.Length <= max && !string.IsNullOrWhiteSpace(value) &&
        value.All(character => character is >= ' ' and <= '~' && character != '|');

    private static Uri? CleanUrl(string value) => Uri.TryCreate(value, UriKind.Absolute, out var uri) &&
        uri.UserInfo.Length == 0 && uri.Query.Length == 0 && uri.Fragment.Length == 0 ? uri : null;

    private static bool ValidReturn(string value, string path) => value.Length <= 255 && !value.Contains('|') &&
        CleanUrl(value) is { } uri && uri.AbsolutePath == path &&
        (uri.Scheme == "https" || uri.Scheme == "http" && uri.IsLoopback);
}

public sealed class VnpayInstallmentTestCustomer
{
    public string Forename { get; set; } = "";
    public string Surname { get; set; } = "";
    public string Mobile { get; set; } = "";
    public string Email { get; set; } = "";
    public string Address { get; set; } = "";
    public string City { get; set; } = "";
    public string Country { get; set; } = "VN";
}
