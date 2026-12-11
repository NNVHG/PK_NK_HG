using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Encodings.Web;
using Dental.Application.Common;
using Dental.Application.Interfaces;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;

namespace Dental.Application.Features.MOD_BIL.Services;

public sealed record VnpayInstallmentPlan(string IssuerCode, string IssuerName, string Scheme, int Months, long PerPeriod, long Total);
public sealed record VnpayInstallmentSelection(string IssuerCode, string Scheme, int Months, long ExpectedPerPeriod, long ExpectedTotal);
public sealed record VnpayInstallmentForm(string Action, string IspTxnId, string DataKey, string TmnCode);

public sealed class VnpayInstallmentSandboxService(HttpClient http, VnpayInstallmentSandboxOptions options,
    IBankTransferRepository invoices, IVnpaySandboxAttempts attempts, TimeProvider clock, VnpaySandboxOptions paySandbox)
{
    private const string Currency = "VND";
    private const string Frequency = "monthly";
    private const string Version = "2.1.1";
    private const string Locale = "vn";
    private const string Prefix = "ISP";
    private const string OrderInfo = "Thu nghiem tra gop nha khoa";
    private static readonly Error GatewayError = new("BIL_ISP_GATEWAY", "Không xác minh được phản hồi VNPAY Installment Sandbox.");
    private static readonly JsonSerializerOptions CompactJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public bool IsConfigured => options.IsConfigured &&
        !string.Equals(options.HashSecret, paySandbox.HashSecret, StringComparison.Ordinal);

    public async Task<Result<IReadOnlyList<VnpayInstallmentPlan>>> QuoteAsync(int invoiceId, CancellationToken ct)
    {
        var invoice = await EligibleInvoiceAsync(invoiceId, ct);
        if (invoice.IsFailure) return Result<IReadOnlyList<VnpayInstallmentPlan>>.Fail(invoice.Error);
        try
        {
            var token = await AuthenticateAsync(ct);
            return Result<IReadOnlyList<VnpayInstallmentPlan>>.Ok(await PlansAsync(Balance(invoice.Value!), token, ct));
        }
        catch (Exception ex) when (GatewayFailure(ex, ct)) { return Result<IReadOnlyList<VnpayInstallmentPlan>>.Fail(GatewayError); }
    }

    public async Task<Result<VnpayInstallmentForm>> StartAsync(int invoiceId, int actor, VnpayInstallmentSelection selection,
        IPAddress? ip, string userAgent, CancellationToken ct)
    {
        if (actor <= 0 || ip is null) return Result<VnpayInstallmentForm>.Fail(Error.Validation);
        var invoice = await EligibleInvoiceAsync(invoiceId, ct);
        if (invoice.IsFailure) return Result<VnpayInstallmentForm>.Fail(invoice.Error);
        try
        {
            var amount = Balance(invoice.Value!);
            var token = await AuthenticateAsync(ct);
            var plan = (await PlansAsync(amount, token, ct)).FirstOrDefault(row => row.IssuerCode == selection.IssuerCode &&
                row.Scheme == selection.Scheme && row.Months == selection.Months &&
                row.PerPeriod == selection.ExpectedPerPeriod && row.Total == selection.ExpectedTotal);
            if (plan is null) return Result<VnpayInstallmentForm>.Fail("BIL_ISP_PLAN", "Phương án trả góp đã thay đổi. Vui lòng tải lại kỳ hạn và kiểm tra chi phí.");

            var id = Guid.NewGuid();
            var form = await InitializeAsync(id, amount, plan, token, ip, userAgent, ct);
            if (!attempts.TryAdd(new(id, actor, invoice.Value!.InvoiceCode, amount / 100m,
                options.CallbackAmount == "Total" ? plan.Total : amount)))
                return Result<VnpayInstallmentForm>.Fail(GatewayError);
            return Result<VnpayInstallmentForm>.Ok(form);
        }
        catch (Exception ex) when (GatewayFailure(ex, ct)) { return Result<VnpayInstallmentForm>.Fail(GatewayError); }
    }

    private async Task<Result<Invoice>> EligibleInvoiceAsync(int invoiceId, CancellationToken ct)
    {
        if (!IsConfigured) return Result<Invoice>.Fail(Error.NotFound);
        if (invoiceId <= 0) return Result<Invoice>.Fail(Error.Validation);
        var invoice = await invoices.GetInvoiceAsync(invoiceId, ct);
        if (invoice is null) return Result<Invoice>.Fail(Error.NotFound);
        var amount = invoice.FinalAmount - invoice.PaidAmount;
        if (!invoice.Visit.IsLocked || invoice.Visit.Status != VisitStatuses.Completed ||
            invoice.Status is not (InvoiceStatus.PendingPayment or InvoiceStatus.PartiallyPaid or InvoiceStatus.PartiallyRefunded) ||
            amount < 1 || amount > 9_999_999_999m || decimal.Truncate(amount) != amount)
            return Result<Invoice>.Fail("BIL_ISP_AMOUNT", "Chỉ thử trả góp trên hóa đơn đã hoàn tất khám và còn số dư hợp lệ.");
        return Result<Invoice>.Ok(invoice);
    }

    private static long Balance(Invoice invoice) => (long)((invoice.FinalAmount - invoice.PaidAmount) * 100);

    private async Task<string> AuthenticateAsync(CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, options.Endpoint("oauth/authenticate"));
        var credentials = new Dictionary<string, string>
        {
            ["clientId"] = options.ClientId, ["username"] = options.Username, ["password"] = options.Password,
        };
        if (options.ClientSecret.Length > 0) credentials["clientSecret"] = options.ClientSecret;
        request.Content = JsonContent.Create(credentials);
        var reply = await SendAsync(request, ct);
        if (reply.GetProperty("data") is not { ValueKind: JsonValueKind.Object } auth ||
            Value(auth, "tokenType") != "Bearer" ||
            Value(auth, "accessToken") is not { Length: > 0 and <= 4096 } token ||
            token.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '_' or '-' or '.')))
            throw new FormatException();
        return token;
    }

    private async Task<IReadOnlyList<VnpayInstallmentPlan>> PlansAsync(long amount, string token, CancellationToken ct)
    {
        var canonical = string.Join('|', options.TerminalCode, Number(amount), Currency);
        var query = $"?tmnCode={options.TerminalCode}&amount={Number(amount)}&currCode={Currency}&secureHash={Signature(canonical)}";
        using var request = new HttpRequestMessage(HttpMethod.Get, options.Endpoint("category/installment-info" + query));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var reply = await SendAsync(request, ct);
        var data = reply.GetProperty("data");
        var raw = data.ValueKind == JsonValueKind.String ? data.GetString()! : data.GetRawText();
        var signature = Value(reply, "secureHash");
        var prefix = "00|" + Value(reply, "rspMsg") + "|";
        using var catalog = JsonDocument.Parse(raw);
        if (signature.Length > 0 && !Verify(signature, prefix + raw) &&
            !Verify(signature, prefix + JsonSerializer.Serialize(catalog.RootElement, CompactJson)))
            throw new FormatException();
        var result = new List<VnpayInstallmentPlan>();
        foreach (var issuer in catalog.RootElement.EnumerateArray())
        {
            var issuerCode = Value(issuer, "issuerCode");
            var issuerName = Value(issuer, "issuerName");
            if (issuerCode.Length is 0 or > 20 || !issuerCode.All(char.IsAsciiLetterOrDigit) || issuerName.Length is 0 or > 120) continue;
            foreach (var card in issuer.GetProperty("schemes").EnumerateArray())
            {
                var scheme = Value(card, "scheme");
                if (scheme is not ("VISA" or "JCB" or "MASTERCARD" or "AMEX")) continue;
                foreach (var term in card.GetProperty("recurringInfo").EnumerateArray())
                {
                    var months = Amount(term, "recurringNumberOfIsp");
                    var total = Amount(term, "totalIspAmount");
                    var perPeriod = Amount(term, "recurringAmount");
                    if (months is not (3 or 6 or 9 or 12) || Value(term, "currCode") != Currency ||
                        Value(term, "recurringFrequency") != Frequency || Amount(term, "amount") != amount ||
                        total < amount || total > 999_999_999_999 || perPeriod <= 0 || perPeriod > total) continue;
                    result.Add(new(issuerCode, issuerName, scheme, (int)months, perPeriod, total));
                }
            }
        }
        return result.Distinct().ToArray();
    }

    private async Task<VnpayInstallmentForm> InitializeAsync(Guid reference, long amount, VnpayInstallmentPlan plan,
        string token, IPAddress ip, string userAgent, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var reqId = Number(now.ToUnixTimeMilliseconds()) + RandomNumberGenerator.GetInt32(10000, 100000).ToString(CultureInfo.InvariantCulture);
        var orderReference = Prefix + reference.ToString("N");
        var mcDate = Timestamp(now);
        var expiryDate = Timestamp(now.AddMinutes(15));
        var address = ip.IsIPv4MappedToIPv6 ? ip.MapToIPv4().ToString() : ip.ToString();
        if (address.Length > 30) throw new FormatException();
        var agent = new string(userAgent.Where(character => character is >= ' ' and <= '~' && character != '|').Take(255).ToArray());
        if (string.IsNullOrWhiteSpace(agent)) agent = "Web";
        var customer = options.TestCustomer;
        var canonical = string.Join('|', reqId, orderReference, OrderInfo, options.TerminalCode, plan.IssuerCode, plan.Scheme,
            Frequency, Number(plan.Months), Number(amount), Currency, "", "", customer.Forename, customer.Surname,
            customer.Mobile, customer.Email, customer.Address, customer.City, customer.Country, address, agent,
            options.ReturnUrl, options.CancelUrl, Version, Locale, mcDate, expiryDate);
        using var request = new HttpRequestMessage(HttpMethod.Post, options.Endpoint("payment/init"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        request.Content = JsonContent.Create(new
        {
            reqId, tmnCode = options.TerminalCode, order = new { orderReference, orderInfo = OrderInfo },
            transaction = new { plan.IssuerCode, plan.Scheme, recurringFrequency = Frequency, recurringNumberOfIsp = plan.Months,
                amount, currCode = Currency, returnUrl = options.ReturnUrl, cancelUrl = options.CancelUrl, mcDate, expiryDate },
            customerInfo = customer, ipAddr = address, userAgent = agent, version = Version, locale = Locale,
            secureHash = Signature(canonical),
        });
        var reply = await SendAsync(request, ct);
        var txn = reply.GetProperty("transaction");
        var id = Value(txn, "id");
        var dataKey = Value(reply, "dataKey");
        var signed = string.Join('|', "00", Value(reply, "rspMsg"), id, Value(txn, "amount"), Value(txn, "currCode"), Value(reply, "addData"), dataKey);
        if (!Verify(Value(reply, "secureHash"), signed) || id.Length != 18 || !id.All(char.IsAsciiDigit) ||
            Amount(txn, "amount") != amount || Value(txn, "currCode") != Currency ||
            dataKey.Length is 0 or > 1000 || dataKey.Any(character => !(char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.')))
            throw new FormatException();
        return new(options.Endpoint("payment/pay").AbsoluteUri, id, dataKey, options.TerminalCode);
    }

    public Result<VnpaySandboxResult> ReadReturn(IReadOnlyDictionary<string, string> fields, int actor)
    {
        var check = Validate(fields);
        if (check.Attempt is not { } attempt)
            return Result<VnpaySandboxResult>.Fail(check.Code == "01" ? Error.NotFound : Error.Validation);
        if (attempt.UserId != actor) return Result<VnpaySandboxResult>.Fail(Error.NotFound);
        return Result<VnpaySandboxResult>.Ok(new(attempt.InvoiceCode, attempt.Amount, check.Succeeded, attempts.Status(attempt.Reference)));
    }

    public VnpayIpnAcknowledgement ReceiveIpn(IReadOnlyDictionary<string, string> fields)
    {
        var check = Validate(fields);
        if (check.Attempt is not { } attempt) return new(check.Code, "Unable to confirm");
        return attempts.TryConfirm(attempt.Reference, check.Succeeded) ? new("00", "Confirm success") : new("02", "Already confirmed");
    }

    private (VnpaySandboxAttempt? Attempt, string Code, bool Succeeded) Validate(IReadOnlyDictionary<string, string> fields)
    {
        if (!IsConfigured || !VnpayPayProtocol.IsSigned(fields, options.TerminalCode, options.HashSecret)) return (null, "97", false);
        var reference = fields.GetValueOrDefault("vnp_TxnRef");
        if (reference is null || !reference.StartsWith(Prefix, StringComparison.Ordinal) ||
            !Guid.TryParseExact(reference.AsSpan(Prefix.Length), "N", out var id) ||
            attempts.Find(id) is not { InstallmentCallbackAmount: { } expected } attempt) return (null, "01", false);
        if (!long.TryParse(fields.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var actual) ||
            actual != expected) return (null, "04", false);
        if (fields.GetValueOrDefault("vnp_OrderInfo") != OrderInfo) return (null, "99", false);
        var code = fields.GetValueOrDefault("vnp_ResponseCode");
        var status = fields.GetValueOrDefault("vnp_TransactionStatus");
        var succeeded = code == "00" && status == "00";
        if (!VnpayPayProtocol.IsResultCode(code) || !VnpayPayProtocol.IsResultCode(status) ||
            succeeded && !VnpayPayProtocol.IsTransactionNo(fields.GetValueOrDefault("vnp_TransactionNo"))) return (null, "99", false);
        return (attempt, "00", succeeded);
    }

    private async Task<JsonElement> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
        var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken: ct);
        if (Value(json, "rspCode") != "00") throw new FormatException();
        return json;
    }

    private static string Number(long number) => number.ToString(CultureInfo.InvariantCulture);
    private static string Timestamp(DateTimeOffset time) => time.ToOffset(TimeSpan.FromHours(7)).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);
    private static string Value(JsonElement node, string field) =>
        node.TryGetProperty(field, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Number ? value.ToString() : "";
    private static long Amount(JsonElement node, string field) =>
        long.TryParse(Value(node, field), NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : -1;
    private string Signature(string canonical) => Convert.ToHexStringLower(Sign(canonical));
    private byte[] Sign(string canonical) => HMACSHA512.HashData(Encoding.UTF8.GetBytes(options.HashSecret), Encoding.UTF8.GetBytes(canonical));
    private bool Verify(string signature, string canonical) => signature.Length == 128 && signature.All(Uri.IsHexDigit) &&
        CryptographicOperations.FixedTimeEquals(Sign(canonical), Convert.FromHexString(signature));
    private static bool GatewayFailure(Exception ex, CancellationToken ct) =>
        ex is HttpRequestException or JsonException or FormatException or InvalidOperationException or KeyNotFoundException ||
        ex is OperationCanceledException && !ct.IsCancellationRequested;
}
