using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Dental.Application.Common;
using Dental.Domain.Entities;

namespace Dental.Application.Features.MOD_BIL.Services;

public sealed class VnpayPaymentOptions
{
    public bool Enabled { get; set; }
    public string TerminalCode { get; set; } = "";
    public string HashSecret { get; set; } = "";
    public string PaymentUrl { get; set; } = "";
    public string ReturnUrl { get; set; } = "";

    public bool IsConfigured => Enabled && TerminalCode is { Length: 8 } &&
        Regex.IsMatch(TerminalCode, @"\A[A-Za-z0-9]{8}\z") && !string.IsNullOrWhiteSpace(HashSecret) && HashSecret.Length >= 16 &&
        Uri.TryCreate(PaymentUrl, UriKind.Absolute, out var gateway) && IsCleanHttps(gateway) &&
        gateway.Host == "pay.vnpay.vn" && gateway.AbsolutePath == "/vpcpay.html" &&
        Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var result) && IsCleanHttps(result) && !result.IsLoopback &&
        result.AbsolutePath == "/management/invoices/vnpay-result";

    private static bool IsCleanHttps(Uri url) => url.Scheme == Uri.UriSchemeHttps &&
        url.IsDefaultPort && url.UserInfo.Length == 0 && url.Query.Length == 0 && url.Fragment.Length == 0;
}

public sealed record VnpayPaymentLink(string PaymentUrl);
public sealed record VnpayPaymentResult(string InvoiceCode, decimal Amount, bool GatewaySucceeded, string IpnStatus);
public sealed record VnpayPaymentNotice(Guid Reference, long AmountInHundredths, bool Succeeded, string? TransactionNo, bool RequiresReview, DateTime? PaidAtUtc);

public interface IVnpayPaymentRepository
{
    Task<Result<VnpayPaymentAttempt>> CreateAsync(int invoiceId, int cashierId, string role, string terminal, DateTime now, CancellationToken ct);
    Task<VnpayPaymentAttempt?> FindAsync(Guid reference, CancellationToken ct);
    Task<string> AcceptAsync(VnpayPaymentNotice notice, string terminal, DateTime now, CancellationToken ct);
    Task<Result<PaymentTransaction>> ConfirmInstallmentAsync(int invoiceId, int cashierId, string role,
        string transactionNo, decimal paidAmount, string conversionNote, DateTime now, string? ipAddress, CancellationToken ct);
}

public sealed class VnpayPaymentService(VnpayPaymentOptions options, IVnpayPaymentRepository repository, TimeProvider clock, VnpaySandboxOptions sandbox)
{
    public bool IsConfigured => options.IsConfigured &&
        !string.Equals(options.TerminalCode, sandbox.TerminalCode, StringComparison.OrdinalIgnoreCase) &&
        !string.Equals(options.HashSecret, sandbox.HashSecret, StringComparison.Ordinal);

    public async Task<Result<VnpayPaymentLink>> StartAsync(int invoiceId, int actor, string role, IPAddress? client, CancellationToken ct)
    {
        if (!IsConfigured) return Result<VnpayPaymentLink>.Fail(Error.NotFound);
        if (invoiceId <= 0 || actor <= 0 || client is null) return Result<VnpayPaymentLink>.Fail(Error.Validation);

        var result = await repository.CreateAsync(invoiceId, actor, role, options.TerminalCode, clock.GetUtcNow().UtcDateTime, ct);
        if (result.IsFailure) return Result<VnpayPaymentLink>.Fail(result.Error);
        var attempt = result.Value!;
        return Result<VnpayPaymentLink>.Ok(new(VnpayPayProtocol.Checkout(options.PaymentUrl, options.ReturnUrl,
            options.TerminalCode, options.HashSecret, attempt.Reference, attempt.Amount, attempt.CreatedAt, attempt.ExpiresAt, client, false)));
    }

    public async Task<Result<VnpayPaymentResult>> ReadReturnAsync(IReadOnlyDictionary<string, string> fields, int actor, CancellationToken ct)
    {
        var validation = Validate(fields);
        if (validation.Notice is not { } notice)
            return Result<VnpayPaymentResult>.Fail("GEN_003", "Không xác minh được phản hồi VNPAY.");

        var attempt = await repository.FindAsync(notice.Reference, ct);
        if (attempt is null || attempt.CashierId != actor || attempt.TerminalCode != options.TerminalCode)
            return Result<VnpayPaymentResult>.Fail(Error.NotFound);
        if (notice.AmountInHundredths != attempt.Amount * 100)
            return Result<VnpayPaymentResult>.Fail("GEN_003", "Số tiền VNPAY không khớp phiên thanh toán.");

        return Result<VnpayPaymentResult>.Ok(new(attempt.Invoice.InvoiceCode, attempt.Amount, notice.Succeeded,
            attempt.Status == VnpayAttemptStatus.Paid ? "Succeeded" : attempt.Status.ToString()));
    }

    public async Task<VnpayIpnAcknowledgement> ReceiveAsync(IReadOnlyDictionary<string, string> fields, CancellationToken ct)
    {
        var (notice, error) = Validate(fields);
        var code = notice is null
            ? error
            : await repository.AcceptAsync(notice, options.TerminalCode, clock.GetUtcNow().UtcDateTime, ct);
        return new(code, code switch
        {
            "00" => "Confirm success",
            "01" => "Order not found",
            "02" => "Order already confirmed",
            "04" => "Invalid amount",
            "97" => "Invalid signature",
            _ => "Unable to confirm"
        });
    }

    private (VnpayPaymentNotice? Notice, string Error) Validate(IReadOnlyDictionary<string, string> fields)
    {
        if (!IsConfigured || !VnpayPayProtocol.IsSigned(fields, options.TerminalCode, options.HashSecret))
            return (null, "97");
        if (!Guid.TryParseExact(fields.GetValueOrDefault("vnp_TxnRef"), "N", out var reference))
            return (null, "01");
        if (!long.TryParse(fields.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
            return (null, "04");
        var code = fields.GetValueOrDefault("vnp_ResponseCode");
        var status = fields.GetValueOrDefault("vnp_TransactionStatus");
        var succeeded = code == "00" && status == "00";
        var number = fields.GetValueOrDefault("vnp_TransactionNo");
        var hasPaymentTime = DateTimeOffset.TryParseExact(fields.GetValueOrDefault("vnp_PayDate") + "+07:00",
            "yyyyMMddHHmmsszzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var localPaymentTime);
        var paidAt = hasPaymentTime ? localPaymentTime.UtcDateTime : (DateTime?)null;
        if (!VnpayPayProtocol.IsResultCode(code) || !VnpayPayProtocol.IsResultCode(status) ||
            succeeded && (!VnpayPayProtocol.IsTransactionNo(number) || paidAt is null))
            return (null, "99");
        return (new(reference, amount, succeeded, VnpayPayProtocol.IsTransactionNo(number) ? number : null,
            !succeeded && (code is "00" or "07"), paidAt), "00");
    }
}
