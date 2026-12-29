using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.DTOs;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;

namespace Dental.Application.Features.MOD_BIL.Services;

public static class CashPaymentRules
{
    public static bool IsSameRequest(PaymentTransaction payment, int invoiceId, int cashierId, CashPaymentRequest request)
        => payment.InvoiceId == invoiceId && payment.CashierId == cashierId && payment.Amount == request.Amount &&
            payment.AmountTendered == request.AmountTendered && payment.PaymentMethod == request.PaymentMethod;
    public static Result Apply(Invoice invoice, decimal amount)
    {
        if (invoice.Visit.Status != VisitStatuses.Completed || !invoice.Visit.IsLocked ||
            invoice.Status != InvoiceStatus.PendingPayment)
            return Result.Failure(new Error("BIL_031", "Chỉ thu tiền khi khám đã hoàn tất và hóa đơn đang chờ thanh toán."));
        if (amount <= 0 || decimal.Truncate(amount) != amount || invoice.PaidAmount != 0 ||
            invoice.FinalAmount <= 0 || amount != invoice.FinalAmount)
            return Result.Failure(new Error("BIL_032", "Số tiền thanh toán phải bằng đúng tổng số tiền cần thanh toán của hóa đơn."));
        invoice.PaidAmount = invoice.FinalAmount;
        invoice.Status = InvoiceStatus.Paid;
        return Result.Success();
    }
}
