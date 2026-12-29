using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Dental.Application.Common;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;

namespace Dental.Application.Features.MOD_BIL.Services;

public static class BankTransferRules
{
    private static readonly Regex CodePattern = new(@"(?<![A-Z0-9])PKNK\s+(INV-\d{8}-\d{4})(?![A-Z0-9-])",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    public static string? InvoiceCode(string? content)
    {
        if (string.IsNullOrWhiteSpace(content) || content.Length > 500) return null;
        var matches = CodePattern.Matches(content);
        return matches.Count == 1 ? matches[0].Groups[1].Value.ToUpperInvariant() : null;
    }
    public static Guid RequestId(string source, string reference)
        => new(SHA256.HashData(Encoding.UTF8.GetBytes($"MOD_BIL:{source}:{reference}")).AsSpan(0, 16));
    public static Result Apply(Invoice invoice, decimal received)
    {
        if (received <= 0 || received > InvoiceServiceSnapshot.MaximumAmount || decimal.Truncate(received) != received)
            return Result.Failure(Error.Validation);
        if (invoice.Visit.Status != VisitStatuses.Completed || !invoice.Visit.IsLocked ||
            invoice.Status != InvoiceStatus.PendingPayment)
            return Result.Failure(new Error("BIL_031", "Chỉ thu tiền khi khám đã hoàn tất và hóa đơn đang chờ thanh toán."));
        if (invoice.PaidAmount != 0 || invoice.FinalAmount <= 0 || received < invoice.FinalAmount)
            return Result.Failure(new Error("BIL_032", "Số tiền chuyển khoản phải đủ để thanh toán toàn bộ hóa đơn."));
        return CashPaymentRules.Apply(invoice, invoice.FinalAmount);
    }
    public static string? ExcessNote(decimal excess) => excess > 0
        ? $"Chuyển dư {excess.ToString("0", CultureInfo.InvariantCulture)} VND, cần hoàn lại cho khách" : null;
}
