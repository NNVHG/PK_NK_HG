using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Dental.Application.Common;
using Dental.Application.Interfaces;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;

namespace Dental.Application.Features.MOD_BIL.Services;

public sealed class VnpaySandboxOptions
{
    public bool Enabled { get; set; }
    public string TerminalCode { get; set; } = "";
    public string HashSecret { get; set; } = "";
    public string PaymentUrl { get; set; } = "https://sandbox.vnpaytest.vn/paymentv2/vpcpay.html";
    public string ReturnUrl { get; set; } = "http://localhost:5173/management/invoices/vnpay-result";

    public bool IsConfigured => Enabled && TerminalCode is { Length: 8 } && Regex.IsMatch(TerminalCode, @"\A[A-Za-z0-9]{8}\z") &&
        !string.IsNullOrWhiteSpace(HashSecret) && HashSecret.Length >= 16 &&
        Uri.TryCreate(PaymentUrl, UriKind.Absolute, out var payment) && payment.Scheme == "https" &&
        payment.Host is "sandbox.vnpaytest.vn" or "sandbox.vnpayment.vn" && payment.IsDefaultPort &&
        payment.AbsolutePath == "/paymentv2/vpcpay.html" && HasNoSuffix(payment) &&
        Uri.TryCreate(ReturnUrl, UriKind.Absolute, out var result) &&
        (result.Scheme == "https" || result.IsLoopback && result.Scheme == "http") &&
        result.AbsolutePath == "/management/invoices/vnpay-result" && HasNoSuffix(result);

    private static bool HasNoSuffix(Uri uri) =>
        string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment);
}

public sealed record VnpaySandboxCheckout(string PaymentUrl);
public sealed record VnpaySandboxResult(string InvoiceCode, decimal Amount, bool GatewaySucceeded, string IpnStatus);
public sealed record VnpayIpnAcknowledgement(string RspCode, string Message);

public sealed record VnpaySandboxAttempt(Guid Reference, int UserId, string InvoiceCode, decimal Amount, long? InstallmentCallbackAmount = null);

public interface IVnpaySandboxAttempts
{
    bool TryAdd(VnpaySandboxAttempt attempt);
    VnpaySandboxAttempt? Find(Guid reference);
    string Status(Guid reference);
    bool TryConfirm(Guid reference, bool succeeded);
}

public sealed class VnpaySandboxService(
    VnpaySandboxOptions options,
    IBankTransferRepository invoices,
    IVnpaySandboxAttempts attempts,
    TimeProvider clock,
    IVnpayPaymentRepository? paymentRepository = null)
{
    public bool IsConfigured => options.IsConfigured;

    public Task<Result<VnpaySandboxCheckout>> StartAsync(int invoiceId, int actorId, IPAddress? clientIp, CancellationToken ct)
        => StartAsync(invoiceId, actorId, RoleCodes.Receptionist, clientIp, ct);

    public async Task<Result<VnpaySandboxCheckout>> StartAsync(int invoiceId, int actorId, string? actorRole, IPAddress? clientIp, CancellationToken ct)
    {
        if (!IsConfigured) return Result<VnpaySandboxCheckout>.Fail(Error.NotFound);
        if (invoiceId <= 0 || actorId <= 0 || clientIp is null) return Result<VnpaySandboxCheckout>.Fail(Error.Validation);

        if (paymentRepository is not null)
        {
            if (string.IsNullOrWhiteSpace(actorRole)) return Result<VnpaySandboxCheckout>.Fail(Error.Forbidden);
            var nowUtc = clock.GetUtcNow().UtcDateTime;
            var created = await paymentRepository.CreateAsync(invoiceId, actorId, actorRole, options.TerminalCode, nowUtc, ct);
            if (created.IsFailure) return Result<VnpaySandboxCheckout>.Fail(created.Error);
            var storedAttempt = created.Value!;
            var checkoutUrl = VnpayPayProtocol.Checkout(
                options.PaymentUrl,
                options.ReturnUrl,
                options.TerminalCode,
                options.HashSecret,
                storedAttempt.Reference,
                storedAttempt.Amount,
                storedAttempt.CreatedAt,
                storedAttempt.ExpiresAt,
                clientIp,
                true);
            return Result<VnpaySandboxCheckout>.Ok(new(checkoutUrl));
        }

        var invoice = await invoices.GetInvoiceAsync(invoiceId, ct);
        if (invoice is null) return Result<VnpaySandboxCheckout>.Fail(Error.NotFound);

        var amount = invoice.FinalAmount - invoice.PaidAmount;
        if (invoice.Status is not (InvoiceStatus.PendingPayment or InvoiceStatus.PartiallyPaid or InvoiceStatus.PartiallyRefunded) ||
            !invoice.Visit.IsLocked || invoice.Visit.Status != VisitStatuses.Completed ||
            amount < 1 || amount > 9_999_999_999m || amount != decimal.Truncate(amount))
            return Result<VnpaySandboxCheckout>.Fail("BIL_VNPAY_AMOUNT", "Hóa đơn chưa có số tiền hợp lệ để thử thanh toán VNPAY.");

        var reference = Guid.NewGuid();
        var now = clock.GetUtcNow();
        var url = VnpayPayProtocol.Checkout(options.PaymentUrl, options.ReturnUrl, options.TerminalCode,
            options.HashSecret, reference, amount, now, now.AddMinutes(15), clientIp, true);
        if (!attempts.TryAdd(new(reference, actorId, invoice.InvoiceCode, amount)))
            return Result<VnpaySandboxCheckout>.Fail("BIL_VNPAY_BUSY", "VNPAY Sandbox đang bận. Vui lòng thử lại sau.");

        return Result<VnpaySandboxCheckout>.Ok(new(url));
    }

    public Result<VnpaySandboxResult> ReadReturn(IReadOnlyDictionary<string, string> fields, int actorId)
    {
        if (!IsConfigured) return Result<VnpaySandboxResult>.Fail(Error.NotFound);
        var check = ValidateCallback(fields);
        if (check.Attempt is not { } attempt)
            return Result<VnpaySandboxResult>.Fail(check.Code == "01"
                ? new Error("GEN_001", "Không tìm thấy phiên Sandbox hoặc phiên đã hết hạn.")
                : new Error("GEN_003", "Không xác minh được kết quả VNPAY Sandbox."));
        if (attempt.UserId != actorId) return Result<VnpaySandboxResult>.Fail(Error.NotFound);
        return Result<VnpaySandboxResult>.Ok(new(attempt.InvoiceCode, attempt.Amount, check.Succeeded, attempts.Status(attempt.Reference)));
    }

    public async Task<Result<VnpaySandboxResult>> ReadReturnAsync(IReadOnlyDictionary<string, string> fields, int actorId, CancellationToken ct)
    {
        if (!IsConfigured) return Result<VnpaySandboxResult>.Fail(Error.NotFound);
        if (paymentRepository is null) return ReadReturn(fields, actorId);

        var validated = ValidateSignedNotice(fields);
        if (validated.Notice is not { } notice)
            return Result<VnpaySandboxResult>.Fail(validated.Code == "01"
                ? new Error("GEN_001", "Không tìm thấy phiên Sandbox hoặc phiên đã hết hạn.")
                : new Error("GEN_003", "Không xác minh được kết quả VNPAY Sandbox."));

        var attempt = await paymentRepository.FindAsync(notice.Reference, ct);
        if (attempt is null || attempt.CashierId != actorId || attempt.TerminalCode != options.TerminalCode)
            return Result<VnpaySandboxResult>.Fail(Error.NotFound);
        if (notice.AmountInHundredths != attempt.Amount * 100)
            return Result<VnpaySandboxResult>.Fail("GEN_003", "Số tiền VNPAY không khớp phiên thanh toán.");

        // Cho phép luồng Sandbox trên localhost tự xác nhận thanh toán khi ReturnUrl có chữ ký hợp lệ.
        if (attempt.Status == VnpayAttemptStatus.Pending)
        {
            await paymentRepository.AcceptAsync(notice, options.TerminalCode, clock.GetUtcNow().UtcDateTime, ct);
            attempt = await paymentRepository.FindAsync(notice.Reference, ct) ?? attempt;
        }

        return Result<VnpaySandboxResult>.Ok(new(
            attempt.Invoice.InvoiceCode,
            attempt.Amount,
            notice.Succeeded,
            attempt.Status == VnpayAttemptStatus.Paid ? "Succeeded" : attempt.Status.ToString()));
    }

    public VnpayIpnAcknowledgement ReceiveIpn(IReadOnlyDictionary<string, string> fields)
    {
        var check = ValidateCallback(fields);
        if (check.Attempt is not { } attempt)
            return check.Code switch
            {
                "01" => new("01", "Order not found"),
                "04" => new("04", "Invalid amount"),
                "97" => new("97", "Invalid signature"),
                _ => new("99", "Invalid response")
            };
        return attempts.TryConfirm(attempt.Reference, check.Succeeded)
            ? new("00", "Confirm success")
            : new("02", "Order already confirmed");
    }

    public async Task<VnpayIpnAcknowledgement> ReceiveIpnAsync(IReadOnlyDictionary<string, string> fields, CancellationToken ct)
    {
        if (paymentRepository is null) return ReceiveIpn(fields);

        var (notice, error) = ValidateSignedNotice(fields);
        var code = notice is null
            ? error
            : await paymentRepository.AcceptAsync(notice, options.TerminalCode, clock.GetUtcNow().UtcDateTime, ct);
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

    private (VnpayPaymentNotice? Notice, string Code) ValidateSignedNotice(IReadOnlyDictionary<string, string> fields)
    {
        if (!IsConfigured || !VnpayPayProtocol.IsSigned(fields, options.TerminalCode, options.HashSecret))
            return (null, "97");
        if (!Guid.TryParseExact(fields.GetValueOrDefault("vnp_TxnRef"), "N", out var reference))
            return (null, "01");
        if (!long.TryParse(fields.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var amount))
            return (null, "04");
        var code = fields.GetValueOrDefault("vnp_ResponseCode");
        var status = fields.GetValueOrDefault("vnp_TransactionStatus");
        if (!VnpayPayProtocol.IsResultCode(code) || !VnpayPayProtocol.IsResultCode(status))
            return (null, "99");

        var succeeded = code == "00" && status == "00";
        var number = fields.GetValueOrDefault("vnp_TransactionNo");
        if (succeeded && !VnpayPayProtocol.IsTransactionNo(number))
            return (null, "99");

        var hasPaymentTime = DateTimeOffset.TryParseExact(fields.GetValueOrDefault("vnp_PayDate") + "+07:00",
            "yyyyMMddHHmmsszzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out var localPaymentTime);
        var paidAt = hasPaymentTime ? localPaymentTime.UtcDateTime : (succeeded ? clock.GetUtcNow().UtcDateTime : (DateTime?)null);
        return (new(reference, amount, succeeded, VnpayPayProtocol.IsTransactionNo(number) ? number : null,
            !succeeded && (code is "00" or "07"), paidAt), "00");
    }

    private (VnpaySandboxAttempt? Attempt, string Code, bool Succeeded) ValidateCallback(IReadOnlyDictionary<string, string> fields)
    {
        if (!IsConfigured || !VnpayPayProtocol.IsSigned(fields, options.TerminalCode, options.HashSecret))
            return (null, "97", false);

        if (!Guid.TryParseExact(fields.GetValueOrDefault("vnp_TxnRef"), "N", out var reference) ||
            attempts.Find(reference) is not { InstallmentCallbackAmount: null } attempt)
            return (null, "01", false);
        if (!long.TryParse(fields.GetValueOrDefault("vnp_Amount"), NumberStyles.None, CultureInfo.InvariantCulture, out var amount) ||
            amount != attempt.Amount * 100)
            return (null, "04", false);

        var responseCode = fields.GetValueOrDefault("vnp_ResponseCode");
        var status = fields.GetValueOrDefault("vnp_TransactionStatus");
        if (!VnpayPayProtocol.IsResultCode(responseCode) || !VnpayPayProtocol.IsResultCode(status)) return (null, "99", false);
        var succeeded = responseCode == "00" && status == "00";
        if (succeeded && !VnpayPayProtocol.IsTransactionNo(fields.GetValueOrDefault("vnp_TransactionNo")))
            return (null, "99", false);

        return (attempt, "00", succeeded);
    }
}
