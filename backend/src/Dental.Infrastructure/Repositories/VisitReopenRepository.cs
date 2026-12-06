using System.Data;
using System.Text.Json;
using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Application.Interfaces;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;
using Dental.Infrastructure.Data;
using Dental.Infrastructure.Features.MOD_BIL;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dental.Infrastructure.Repositories;

public sealed class VisitReopenRepository(DentalDbContext db) : IVisitReopenRepository
{
    private static List<VisitUnlockRecord> ReadUnlocks(string? json)
        => string.IsNullOrEmpty(json) ? [] : JsonSerializer.Deserialize<List<VisitUnlockRecord>>(json) ?? [];

    public async Task<IReadOnlyList<VisitUnlockRecord>> GetHistoryAsync(int visitId, CancellationToken ct = default)
    {
        var json = await db.Visits.AsNoTracking().Where(x => x.VisitId == visitId).Select(x => x.UnlockHistoryJson).FirstOrDefaultAsync(ct);
        return ReadUnlocks(json).OrderByDescending(x => x.Id).ToList();
    }
    public async Task<Result<VisitUnlockRecord>> ReopenAsync(int visitId, int actor, string reason, string? ip, CancellationToken ct = default)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var committed = false;
        try
        {
            var visit = await db.Visits.FirstOrDefaultAsync(x => x.VisitId == visitId, ct);
            if (visit is null) return Fail(Error.NotFound);
            var invoice = await db.Invoices.FirstOrDefaultAsync(x => x.VisitId == visitId && x.Status != InvoiceStatus.Cancelled, ct);
            if (invoice is not null && await VnpayPaymentRepository.HasUnresolvedPaymentAsync(db, invoice.Id, DateTime.UtcNow, ct))
                return Fail(VnpayPaymentRepository.PaymentLocked);
            var hasPreviousPayment = await db.Invoices.AnyAsync(x => x.VisitId == visitId && x.PaidAmount != 0, ct)
                || await db.PaymentTransactions.AnyAsync(x => x.Invoice.VisitId == visitId && x.Amount > 0, ct);
            var validation = VisitReopenRules.Validate(visit, invoice, hasPreviousPayment);
            if (validation.IsFailure) return Fail(validation.Error);
            var queue = await db.QueueEntries.FirstOrDefaultAsync(x => x.VisitId == visitId, ct);
            if (queue is null || queue.Status != QueueStatus.Completed)
                return Fail(new Error("BIL_011", "Không thể mở lại lượt khám có trạng thái hàng đợi không phù hợp."));
            var now = DateTime.UtcNow;
            if (invoice is not null) invoice.Status = InvoiceStatus.Cancelled;
            // DL263: correction is not a new physical consultation. Keep queue and actual clinical timestamps.
            visit.IsLocked = false; visit.Status = VisitStatuses.Correcting; visit.UpdatedAt = now;
            var unlocks = ReadUnlocks(visit.UnlockHistoryJson);
            var nextId = unlocks.Count == 0 ? 1 : unlocks.Max(u => u.Id) + 1;
            var record = new VisitUnlockRecord { Id = nextId, VisitId = visitId, ActorUserId = actor, Reason = reason,
                CancelledInvoiceId = invoice?.Id, CreatedAt = now };
            unlocks.Add(record);
            visit.UnlockHistoryJson = JsonSerializer.Serialize(unlocks);
            await db.SaveChangesAsync(ct);
            // DL-159 hòa giải DL-158 theo AGENTS §6: lý do chỉ lưu trong lịch sử bảo vệ; audit tham chiếu ID.
            // Lưu lý do ở bản ghi được bảo vệ, audit chỉ tham chiếu để tránh rò nội dung bệnh án.
            var detail = JsonSerializer.Serialize(new { unlockRecordId = record.Id, cancelledInvoiceId = record.CancelledInvoiceId, mode = VisitStatuses.Correcting });
            db.AuditLogs.Add(new AuditLog { UserId = actor, Action = "MOD_PAT_VISIT_UNLOCKED", EntityType = "Visit",
                EntityId = visitId, Detail = detail, IpAddress = ip, CreatedAt = now });
            if (invoice is not null)
                db.AuditLogs.Add(new AuditLog { UserId = actor, Action = "MOD_BIL_DRAFT_CANCELLED_FOR_CORRECTION",
                    EntityType = "Invoice", EntityId = invoice.Id, Detail = detail, IpAddress = ip, CreatedAt = now });
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct); committed = true;
            return Result<VisitUnlockRecord>.Success(record);
        }
        catch (Exception error) when (error.GetBaseException() is PostgresException { SqlState: "40001" or "40P01" or "23505" })
        {
            await transaction.RollbackAsync(CancellationToken.None);
            return Fail(new Error("BIL_006", "Có thao tác đồng thời; tải lại hồ sơ trước khi thử lại."));
        }
        finally { if (!committed) db.ChangeTracker.Clear(); }
    }

    private static Result<VisitUnlockRecord> Fail(Error error) => Result<VisitUnlockRecord>.Failure(error);
}
