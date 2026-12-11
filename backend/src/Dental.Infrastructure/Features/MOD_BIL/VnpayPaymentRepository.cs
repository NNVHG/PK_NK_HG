using System.Data;
using System.Text.Json;
using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;
using Dental.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Dental.Infrastructure.Features.MOD_BIL;

public sealed class VnpayPaymentRepository(DentalDbContext db) : IVnpayPaymentRepository
{
    public static readonly Error PaymentLocked = new("BIL_VNPAY_PENDING",
        "Hóa đơn có giao dịch VNPAY đang xử lý hoặc cần đối soát. Vui lòng kiểm tra trước khi thu thêm.");

    public static Task<bool> HasUnresolvedPaymentAsync(DentalDbContext db, int invoiceId, DateTime now, CancellationToken ct) =>
        db.VnpayPaymentAttempts.AnyAsync(attempt => attempt.InvoiceId == invoiceId &&
            (attempt.Status == VnpayAttemptStatus.NeedsReview ||
             attempt.Status == VnpayAttemptStatus.Pending && attempt.ExpiresAt > now), ct);

    public Task<VnpayPaymentAttempt?> FindAsync(Guid reference, CancellationToken ct) =>
        db.VnpayPaymentAttempts.AsNoTracking().Include(attempt => attempt.Invoice)
            .SingleOrDefaultAsync(attempt => attempt.Reference == reference, ct);

    public async Task<Result<VnpayPaymentAttempt>> CreateAsync(int invoiceId, int cashierId, string role,
        string terminal, DateTime now, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (role is not (RoleCodes.Admin or RoleCodes.Receptionist) ||
                !await db.Users.AnyAsync(user => user.UserId == cashierId && user.IsActive && !user.RequiresPhoneActivation && user.Role.RoleCode == role, ct))
                return Result<VnpayPaymentAttempt>.Fail(Error.Forbidden);

            var invoice = await db.Invoices.AsNoTracking().Include(item => item.Visit).SingleOrDefaultAsync(item => item.Id == invoiceId, ct);
            if (invoice is null) return Result<VnpayPaymentAttempt>.Fail(Error.NotFound);

            var open = await db.VnpayPaymentAttempts.AsNoTracking()
                .Where(attempt => attempt.InvoiceId == invoiceId && (attempt.Status == VnpayAttemptStatus.NeedsReview ||
                    attempt.Status == VnpayAttemptStatus.Pending && attempt.ExpiresAt > now))
                .OrderByDescending(attempt => attempt.Status).ThenByDescending(attempt => attempt.CreatedAt)
                .FirstOrDefaultAsync(ct);
            if (open is not null)
            {
                if (open.Status != VnpayAttemptStatus.Pending || open.CashierId != cashierId || open.TerminalCode != terminal)
                    return Result<VnpayPaymentAttempt>.Fail(PaymentLocked);
                await transaction.CommitAsync(ct);
                return Result<VnpayPaymentAttempt>.Ok(open);
            }

            var amount = invoice.FinalAmount - invoice.PaidAmount;
            if (invoice.Status is not (InvoiceStatus.PendingPayment or InvoiceStatus.PartiallyPaid or InvoiceStatus.PartiallyRefunded) ||
                invoice.Visit.Status != VisitStatuses.Completed || !invoice.Visit.IsLocked ||
                amount < 5000 || amount > 9_999_999_999m || decimal.Truncate(amount) != amount)
                return Result<VnpayPaymentAttempt>.Fail("BIL_VNPAY_AMOUNT",
                    "VNPAY yêu cầu hóa đơn đã hoàn tất khám và số tiền phải thu tối thiểu 5.000 đồng.");

            var attempt = new VnpayPaymentAttempt
            {
                Reference = Guid.NewGuid(), InvoiceId = invoiceId, CashierId = cashierId, TerminalCode = terminal,
                Amount = amount, CreatedAt = now, ExpiresAt = now.AddMinutes(15), Status = VnpayAttemptStatus.Pending
            };
            db.VnpayPaymentAttempts.Add(attempt);
            RecordAudit(attempt, now, "MOD_BIL_VNPAY_STARTED");
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Result<VnpayPaymentAttempt>.Ok(attempt);
        }
        catch (Exception error) when (PostgresConflictDetector.IsPostgresWriteConflict(error))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return Result<VnpayPaymentAttempt>.Fail(PaymentLocked);
        }
    }

    public async Task<string> AcceptAsync(VnpayPaymentNotice notice, string terminal, DateTime now, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var attempt = await db.VnpayPaymentAttempts.Include(item => item.Invoice).ThenInclude(invoice => invoice.Visit)
                .SingleOrDefaultAsync(item => item.Reference == notice.Reference, ct);
            if (attempt is null || attempt.TerminalCode != terminal) return "01";
            if (notice.AmountInHundredths != attempt.Amount * 100) return "04";
            if (attempt.Status is VnpayAttemptStatus.Paid or VnpayAttemptStatus.NeedsReview ||
                attempt.Status == VnpayAttemptStatus.Failed && !notice.Succeeded) return "02";

            attempt.GatewayTransactionNo = notice.TransactionNo;
            if (notice.Succeeded && notice.PaidAtUtc is { } paidAt && CashPaymentRules.Apply(attempt.Invoice, attempt.Amount).IsSuccess)
            {
                db.PaymentTransactions.Add(new PaymentTransaction
                {
                    InvoiceId = attempt.InvoiceId, CashierId = attempt.CashierId, Amount = attempt.Amount, PaidAt = paidAt,
                    AmountTendered = attempt.Amount, BankReceivedAmount = attempt.Amount, ChangeAmount = 0,
                    PaymentMethod = VnpayPaymentAttempt.Method, Source = VnpayPaymentAttempt.Method,
                    TransactionReference = "VN:" + notice.TransactionNo, RequestId = attempt.Reference
                });
                attempt.Status = VnpayAttemptStatus.Paid;
            }
            else
            {
                attempt.Status = notice.Succeeded || notice.RequiresReview
                    ? VnpayAttemptStatus.NeedsReview : VnpayAttemptStatus.Failed;
            }
            RecordAudit(attempt, now, "MOD_BIL_VNPAY_IPN");
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return "00";
        }
        catch (Exception error) when (PostgresConflictDetector.IsPostgresWriteConflict(error))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return "99";
        }
    }

    public async Task<Result<PaymentTransaction>> ConfirmInstallmentAsync(int invoiceId, int cashierId, string role,
        string transactionNo, decimal paidAmount, string conversionNote, DateTime now, string? ipAddress, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            if (role is not (RoleCodes.Admin or RoleCodes.Receptionist) ||
                !await db.Users.AnyAsync(user => user.UserId == cashierId && user.IsActive &&
                    !user.RequiresPhoneActivation && user.Role.RoleCode == role, ct))
                return Result<PaymentTransaction>.Fail(Error.Forbidden);

            var reference = "VN:" + transactionNo;
            var existing = await db.PaymentTransactions.AsNoTracking().SingleOrDefaultAsync(row => row.TransactionReference == reference, ct);
            if (existing is not null)
            {
                if (existing.InvoiceId != invoiceId || existing.Amount != paidAmount ||
                    existing.Source != VnpayPaymentAttempt.InstallmentSource)
                    return Result<PaymentTransaction>.Fail(ManualBankTransferService.ReferenceConflict);
                await transaction.CommitAsync(ct);
                return Result<PaymentTransaction>.Ok(existing);
            }

            var invoice = await db.Invoices.Include(row => row.Visit).SingleOrDefaultAsync(row => row.Id == invoiceId, ct);
            if (invoice is null) return Result<PaymentTransaction>.Fail(Error.NotFound);
            if (await HasUnresolvedPaymentAsync(db, invoiceId, now, ct)) return Result<PaymentTransaction>.Fail(PaymentLocked);
            if (invoice.FinalAmount - invoice.PaidAmount != paidAmount)
                return Result<PaymentTransaction>.Fail(ManualBankTransferService.StaleBalance);

            var apply = CashPaymentRules.Apply(invoice, paidAmount);
            if (apply.IsFailure) return Result<PaymentTransaction>.Fail(apply.Error);

            var payment = new PaymentTransaction
            {
                InvoiceId = invoiceId, CashierId = cashierId, Amount = paidAmount, PaidAt = now,
                AmountTendered = paidAmount, BankReceivedAmount = paidAmount, ChangeAmount = 0,
                PaymentMethod = VnpayPaymentAttempt.Method, Source = VnpayPaymentAttempt.InstallmentSource,
                TransactionReference = reference, RequestId = Guid.NewGuid(), Note = conversionNote,
            };
            db.PaymentTransactions.Add(payment);
            await db.SaveChangesAsync(ct);
            db.AuditLogs.Add(new AuditLog
            {
                UserId = cashierId, Action = "MOD_BIL_VNPAY_INSTALLMENT_CONFIRMED", EntityType = "Invoice",
                EntityId = invoiceId, CreatedAt = now, IpAddress = ipAddress,
                Detail = JsonSerializer.Serialize(new { paymentId = payment.Id, paidAmount, reference, conversionNote }),
            });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return Result<PaymentTransaction>.Ok(payment);
        }
        catch (Exception error) when (PostgresConflictDetector.IsPostgresWriteConflict(error))
        {
            await transaction.RollbackAsync(CancellationToken.None);
            db.ChangeTracker.Clear();
            return Result<PaymentTransaction>.Fail("BIL_006", "Có thao tác đồng thời. Đối chiếu hóa đơn và thử lại cùng mã giao dịch đã thu.");
        }
    }

    private void RecordAudit(VnpayPaymentAttempt attempt, DateTime now, string action)
    {
        db.AuditLogs.Add(new AuditLog
        {
            Action = action, UserId = attempt.CashierId, EntityType = "Invoice", EntityId = attempt.InvoiceId, CreatedAt = now,
            Detail = JsonSerializer.Serialize(new { attempt.Reference, attempt.Amount, attempt.GatewayTransactionNo, Status = attempt.Status.ToString() })
        });
    }
}
