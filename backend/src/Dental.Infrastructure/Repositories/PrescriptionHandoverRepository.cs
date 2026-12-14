using System.Data;
using System.Text.Json;
using Dental.Application.Common;
using Dental.Application.Features.MOD_RX;
using Dental.Application.Features.MOD_RX.DTOs;
using Dental.Application.Features.MOD_RX.Services;
using Dental.Application.Interfaces;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;
using Dental.Infrastructure.Data;
using Dental.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
namespace Dental.Infrastructure.Repositories;
public sealed class PrescriptionHandoverRepository(DentalDbContext db, VietnamClock clock) : IPrescriptionHandoverRepository
{
    private static readonly Error Locked = new("RX_HANDOVER_LOCKED", "Không thể bàn giao hoặc hoàn tác theo trạng thái và thời hạn hiện tại. Tải lại để đối chiếu.");
    private static readonly Error Conflict = new("RX_HANDOVER_CONFLICT", "Đơn đã thay đổi. Tải lại để đối chiếu trước khi thao tác.");
    private async Task<Prescription?> LoadAsync(int id, int actorId, string role, CancellationToken ct)
    {
        if (!await db.Users.AnyAsync(u => u.UserId == actorId && u.IsActive && u.Role.RoleCode == role, ct)) return null;
        var rx = await db.Prescriptions.Include(p => p.Visit).Include(p => p.Invoice).SingleOrDefaultAsync(p => p.Id == id, ct);
        if (rx is null || role == RoleCodes.Dentist && rx.Visit.DentistId != actorId ||
            role == RoleCodes.Patient && !await db.Patients.AnyAsync(p =>
                p.PatientId == rx.Visit.PatientId && p.IsActive && (
                    p.UserId == actorId ||
                    db.PatientGuardians.Any(g =>
                        g.WardPatientId == p.PatientId &&
                        g.IsActive &&
                        g.GuardianPatient!.UserId == actorId)),
                ct)) return null;
        return rx;
    }
    private static bool Active(Prescription p) => !p.IsCancelled && p.Visit.Status != VisitStatuses.Cancelled;
    private async Task<bool> SettledAsync(Prescription p, CancellationToken ct)
    {
        if (p.Invoice is not {} invoice || invoice.VisitId != p.VisitId || invoice.Status is not (InvoiceStatus.Paid or InvoiceStatus.PartiallyRefunded) ||
            invoice.PaidAmount < 0 || invoice.FinalAmount < 0 || invoice.PaidAmount != invoice.FinalAmount) return false;
        // DL-301: a status flag cannot replace refund provenance or the unrefunded medicine-line check.
        if (invoice.Status == InvoiceStatus.PartiallyRefunded && !await db.InvoiceRefunds.AnyAsync(r => r.InvoiceId == invoice.Id && r.Status == InvoiceRefundStatuses.Approved, ct)) return false;
        var refundedJsons = await db.InvoiceRefunds.AsNoTracking()
            .Where(r => r.InvoiceId == invoice.Id && r.Status == InvoiceRefundStatuses.Approved)
            .Select(r => r.ItemsJson)
            .ToListAsync(ct);
        var refundedItemIds = refundedJsons
            .SelectMany(json => (JsonSerializer.Deserialize<List<InvoiceRefundItem>>(json) ?? []).Select(x => x.InvoiceItemId))
            .Distinct()
            .ToArray();
        if (refundedItemIds.Length == 0) return true;
        var rxItems = db.PrescriptionItems.Where(x => x.PrescriptionId == p.Id).Select(x => x.Id);
        return !await db.InvoiceItems.AnyAsync(item => refundedItemIds.Contains(item.Id) && item.ItemType == "Medicine" &&
            item.SourcePrescriptionItemId.HasValue && rxItems.Contains(item.SourcePrescriptionItemId.Value), ct);
    }
    private bool InWindow(Prescription p) => p.DispensedAt is DateTime at && at <= clock.UtcNow && clock.UtcNow - at <= TimeSpan.FromMinutes(30);
    private bool MayUndo(Prescription p, int actorId, string role) => Active(p) && PrescriptionHandoverService.CanWrite(role) && InWindow(p) && (role == RoleCodes.Admin || p.DispensedBy == actorId);
    private async Task<PrescriptionHandoverStatus> StatusAsync(Prescription rx, int actorId, string role, CancellationToken ct)
    {
        var patient = await db.Patients.AsNoTracking().SingleAsync(p => p.PatientId == rx.Visit.PatientId, ct);
        var required = patient.DateOfBirth.AddYears(15) > clock.Today;
        var expires = rx.CreatedAt.AddDays(5); // Q-267: elapsed five days from the saved prescribing timestamp.
        var settled = await SettledAsync(rx, ct);
        var ready = Active(rx) && rx.DispensedAt is null && settled && rx.Version < int.MaxValue;
        var authorized = PrescriptionHandoverService.CanWrite(role);
        var stock = role == RoleCodes.Patient ? null : await new MedicineStockLedger(db, clock).InspectAsync(rx, ct);
        var stockReady = stock?.CanFulfill != false;
        var name = rx.DispensedBy is int userId ? await db.Users.Where(u => u.UserId == userId).Select(u => u.FullName).SingleOrDefaultAsync(ct) : null;
        return new(rx.Id, rx.VisitId, rx.Version, rx.PrescriptionCode, patient.FullName, required, expires,
            rx.DispensedAt, name, rx.ReceivedByProxy, rx.ReceiverName, rx.ReceiverPhone,
            ready && stockReady && authorized && clock.UtcNow <= expires && rx.CreatedAt <= clock.UtcNow,
            MayUndo(rx, actorId, role) && rx.Version < int.MaxValue,
            ready && stockReady && role == RoleCodes.Admin && clock.UtcNow > expires,
            !Active(rx) ? "Đơn hoặc lần khám đã hủy." : rx.DispensedAt is not null ? "Đơn đã giao thuốc." : !settled ? "Chỉ giao thuốc khi phần còn lại đã thanh toán đủ sau chiết khấu và toàn bộ thuốc cần giao chưa bị hoàn." : !stockReady ? MedicineStockLedger.Insufficient.Message : clock.UtcNow > expires ? "Đơn quá hạn cấp phát 5 ngày; chỉ Admin được xác nhận ngoại lệ có lý do." : !authorized ? "Bạn chỉ có quyền xem thông tin bàn giao." : null, stock);
    }
    public async Task<Result<PrescriptionHandoverStatus>> ReadAsync(int id, int actorId, string role, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var rx = await LoadAsync(id, actorId, role, ct);
        if (rx is null) return Result<PrescriptionHandoverStatus>.Failure(Error.NotFound);
        var status = await StatusAsync(rx, actorId, role, ct);
        await tx.CommitAsync(ct); return Result<PrescriptionHandoverStatus>.Success(status);
    }
    public Task<Result<PrescriptionHandoverStatus>> DispenseAsync(int id, int actorId, string role, PrescriptionDispenseRequest request, string? ip, CancellationToken ct) =>
        ChangeAsync(id, actorId, role, request, null, ip, ct);
    public Task<Result<PrescriptionHandoverStatus>> UndoAsync(int id, int actorId, string role, PrescriptionUndoDispenseRequest request, string? ip, CancellationToken ct) =>
        ChangeAsync(id, actorId, role, null, request, ip, ct);
    private async Task<Result<PrescriptionHandoverStatus>> ChangeAsync(int id, int actorId, string role, PrescriptionDispenseRequest? dispense, PrescriptionUndoDispenseRequest? undo, string? ip, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var committed = false;
        try
        {
            if (!PrescriptionHandoverService.CanWrite(role)) return Result<PrescriptionHandoverStatus>.Failure(Error.Forbidden);
            var rx = await LoadAsync(id, actorId, role, ct);
            if (rx is null) return Result<PrescriptionHandoverStatus>.Failure(Error.NotFound);
            var expected = dispense?.ExpectedVersion ?? undo!.ExpectedVersion;
            if (rx.Version != expected || rx.Version == int.MaxValue) return Result<PrescriptionHandoverStatus>.Failure(Conflict);
            var status = await StatusAsync(rx, actorId, role, ct);
            if (dispense is not null && status.Stock?.CanFulfill == false && Active(rx) && rx.DispensedAt is null && await SettledAsync(rx, ct))
                return Result<PrescriptionHandoverStatus>.Failure(MedicineStockLedger.Insufficient);
            var action = undo is null ? "PRESCRIPTION_DISPENSED" : "PRESCRIPTION_DISPENSE_UNDONE";
            if (undo is not null && !status.CanUndo || dispense is not null && !(status.CanDispense || status.CanOverrideExpired && dispense.OverrideExpired))
                return Result<PrescriptionHandoverStatus>.Failure(Locked);
            if (dispense is not null && status.ReceiverRequired && (!dispense.ReceivedByProxy || string.IsNullOrWhiteSpace(dispense.ReceiverName) || string.IsNullOrWhiteSpace(dispense.ReceiverPhone)))
                return Result<PrescriptionHandoverStatus>.Failure(new("RX_RECEIVER_REQUIRED", "Bệnh nhân dưới 15 tuổi cần họ tên và số điện thoại người nhận thay."));
            var existingEvents = rx.GetDispenseHistory();
            var nextEventId = (existingEvents.Count == 0 ? 0 : existingEvents.Max(e => e.Id)) + 1;
            var eventDraft = new PrescriptionDispenseEvent
            {
                Id = nextEventId,
                PrescriptionId = rx.Id,
                PrescriptionVersion = rx.Version + 1,
                Action = action,
                PerformedAt = clock.UtcNow,
                PerformedBy = actorId,
                ReceivedByProxy = dispense?.ReceivedByProxy ?? rx.ReceivedByProxy,
                ReceiverName = dispense is null ? rx.ReceiverName : dispense.ReceivedByProxy ? dispense.ReceiverName?.Trim() : null,
                ReceiverPhone = dispense is null ? rx.ReceiverPhone : dispense.ReceivedByProxy ? dispense.ReceiverPhone?.Trim() : null,
                Reason = undo?.Reason.Trim() ?? (dispense?.OverrideExpired == true ? dispense.OverrideReason?.Trim() : null),
                ExpiryOverridden = dispense?.OverrideExpired == true && status.CanOverrideExpired
            };
            if (dispense is not null)
            {
                var issued = await new MedicineStockLedger(db, clock).IssueAsync(rx, eventDraft, actorId, ct);
                if (!issued.IsSuccess) return Result<PrescriptionHandoverStatus>.Failure(issued.Error);
                if (status.Stock?.NeedsDeduction == true)
                    db.AuditLogs.Add(new AuditLog { UserId = actorId, EntityType = "Prescription", EntityId = rx.Id, Action = "MOD_RX_STOCK_ISSUED", CreatedAt = clock.UtcNow,
                        Detail = JsonSerializer.Serialize(new { previousVersion = expected, lines = status.Stock.Lines.Select(l => new { l.MedicineId, l.Quantity }) }) });
            }
            var record = rx.AppendDispenseEvent(eventDraft);
            if (dispense is not null)
            {
                rx.DispensedAt = clock.UtcNow; rx.DispensedBy = actorId; rx.ReceivedByProxy = record.ReceivedByProxy;
                rx.ReceiverName = string.IsNullOrWhiteSpace(record.ReceiverName) ? null : record.ReceiverName;
                rx.ReceiverPhone = string.IsNullOrWhiteSpace(record.ReceiverPhone) ? null : record.ReceiverPhone;
                rx.DispenseNote = record.ReceivedByProxy ? $"Người nhận thay: {rx.ReceiverName ?? "Chưa ghi nhận"}; SĐT: {rx.ReceiverPhone ?? "Chưa ghi nhận"}" : null;
            }
            else { rx.DispensedAt = null; rx.DispensedBy = null; rx.ReceivedByProxy = false; rx.ReceiverName = null; rx.ReceiverPhone = null; rx.DispenseNote = null; }
            rx.Version++; rx.UpdatedAt = clock.UtcNow;
            // Reason/receiver details remain in protected medical history, not in generic audit logs.
            db.AuditLogs.Add(new AuditLog { UserId = actorId, EntityType = "Prescription", EntityId = rx.Id, Action = action, CreatedAt = clock.UtcNow, IpAddress = ip,
                Detail = JsonSerializer.Serialize(new { rx.Version, previousVersion = expected, record.ExpiryOverridden, trigger = "handover" }) });
            await db.SavePrescriptionHandoverAsync(ct);
            var result = await StatusAsync(rx, actorId, role, ct);
            await tx.CommitAsync(ct); committed = true;
            return Result<PrescriptionHandoverStatus>.Success(result);
        }
        catch (Exception error) when (PostgresConflictDetector.IsConcurrencyOrWriteConflict(error)) { return Result<PrescriptionHandoverStatus>.Failure(Conflict); }
        finally { if (!committed) db.ChangeTracker.Clear(); }
    }
}
