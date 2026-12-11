using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.DTOs;
using Dental.Domain.Constants;

namespace Dental.Application.Features.MOD_BIL.Services;

public sealed class VnpayInstallmentOptions
{
    public bool Enabled { get; set; }
}

public sealed record VnpayInstallmentConfirmation(
    string? TransactionNo, decimal PaidAmount, string? ConversionStatus, bool Confirmed);

public sealed class VnpayInstallmentService(
    VnpayInstallmentOptions options, IVnpayPaymentRepository repository, TimeProvider clock)
{
    public bool IsEnabled => options.Enabled;

    public async Task<Result<CashPaymentResponse>> ConfirmAsync(int invoiceId, int actor, string? role,
        VnpayInstallmentConfirmation request, string? ipAddress, CancellationToken ct)
    {
        if (!IsEnabled) return Result<CashPaymentResponse>.Fail(Error.NotFound);
        if (actor <= 0 || role is not (RoleCodes.Admin or RoleCodes.Receptionist))
            return Result<CashPaymentResponse>.Fail(Error.Forbidden);

        var number = request.TransactionNo?.Trim();
        var conversionNote = request.ConversionStatus switch
        {
            "Pending" => "Chờ kết quả chuyển đổi",
            "Approved" => "Ngân hàng đã duyệt chuyển đổi",
            "Declined" => "Chuyển đổi không thành công",
            _ => null,
        };
        if (!request.Confirmed || invoiceId <= 0 || !VnpayPayProtocol.IsTransactionNo(number) || conversionNote is null ||
            request.PaidAmount <= 0 || request.PaidAmount > 9_999_999_999m || decimal.Truncate(request.PaidAmount) != request.PaidAmount)
            return Result<CashPaymentResponse>.Fail("GEN_003", "Kiểm tra mã giao dịch, số tiền thực thu, trạng thái chuyển đổi và xác nhận đối chiếu.");

        var result = await repository.ConfirmInstallmentAsync(invoiceId, actor, role, number!, request.PaidAmount,
            conversionNote, clock.GetUtcNow().UtcDateTime, ipAddress, ct);
        return result.IsFailure
            ? Result<CashPaymentResponse>.Fail(result.Error)
            : Result<CashPaymentResponse>.Ok(CashPaymentService.Map(result.Value!));
    }
}
