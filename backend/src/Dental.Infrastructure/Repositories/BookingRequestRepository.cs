using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using Dental.Application.Common;
using Dental.Application.Features.MOD_APP;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Infrastructure.Data;
using Dental.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;

namespace Dental.Infrastructure.Repositories;

public sealed class BookingRequestRepository(DentalDbContext db, VietnamClock clock) : IBookingRequestRepository
{
    public static string Digest(BookingIntent intent, int? actor)
        => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { intent, actor })));

    private Task<bool> Staff(int actor, string role, CancellationToken ct)
        => role is RoleCodes.Admin or RoleCodes.Receptionist
            ? db.Users.AnyAsync(u => u.UserId == actor && u.IsActive && u.Role.RoleCode == role, ct)
            : Task.FromResult(false);

    public async Task<PublicBookingCatalog> CatalogAsync(CancellationToken ct)
    {
        var s = await ClinicScheduleReader.ReadAsync(db, ct);
        return new(clock.Today.ToString("yyyy-MM-dd"), s.Schedule.Slots().Select(t => t.ToString("HH:mm")).ToArray(), s.Schedule.DurationMinutes, s.Revision);
    }

    public async Task<Result<bool>> ValidateAsync(BookingIntent i, int? actor, string? role, CancellationToken ct)
    {
        if (actor.HasValue && !(role == RoleCodes.Patient && await db.Users.AnyAsync(u => u.UserId == actor && u.IsActive && u.Role.RoleCode == RoleCodes.Patient && u.Phone == i.Phone, ct)))
            return Result<bool>.Failure(Error.Forbidden);
        if (i.PatientId.HasValue && (!actor.HasValue || !await db.Patients.AnyAsync(p => p.PatientId == i.PatientId && p.IsActive && p.UserId == actor && p.FullName == i.FullName.Trim() && p.DateOfBirth == i.DateOfBirth, ct)))
            return Result<bool>.Failure(Error.NotFound);
        var s = await ClinicScheduleReader.ReadAsync(db, ct);
        if (s.Revision != i.ScheduleRevision)
            return Result<bool>.Failure(new Error("APP_REQUEST_SCHEDULE", "Giờ làm việc vừa thay đổi. Hãy kiểm tra lại giờ hẹn trước khi gửi."));
        if (!s.Schedule.AllowsAppointmentStart(i.SlotTime))
            return Result<bool>.Failure(Error.AppointmentInvalidTime);
        var today = clock.Today;
        if (i.AppointmentDate < today)
            return Result<bool>.Failure(Error.AppointmentDateInPast);
        if (i.AppointmentDate > AppointmentBookingWindow.LatestDate(today))
            return Result<bool>.Failure(Error.AppointmentDateTooFar);
        var nowVietnamTime = TimeOnly.FromDateTime(clock.Now);
        if (i.AppointmentDate == today && i.SlotTime <= nowVietnamTime)
        {
            var closedMessage = !s.Schedule.Slots().Any(t => t > nowVietnamTime)
                ? "Nha khoa đã hết giờ làm việc hôm nay, hãy đặt lịch cho ngày mai để hàm răng chắc khỏe."
                : "Không thể đặt lịch cho khung giờ đã qua trong ngày.";
            return Result<bool>.Failure(Error.AppointmentInvalidTime.Code, closedMessage);
        }
        if (i.DentistId.HasValue) return Result<bool>.Failure(Error.Validation);
        return Result<bool>.Success(true);
    }

    public async Task<BookingReceipt?> ReplayAsync(SubmitBookingRequest request, int? actor, CancellationToken ct)
    {
        if (actor.HasValue && !await db.Users.AnyAsync(u => u.UserId == actor && u.IsActive && u.Role.RoleCode == RoleCodes.Patient, ct))
            return null;
        var digest = Digest(request.Intent, actor);
        var row = await db.Appointments.AsNoTracking()
            .Where(x => x.Source == "Online" && x.ClientRequestId == request.ClientRequestId && x.IntentDigest == digest && x.SubmittedByUserId == actor)
            .Select(x => new { x.ClientRequestId, x.Status })
            .SingleOrDefaultAsync(ct);
        return row?.ClientRequestId is Guid reqId
            ? new BookingReceipt(reqId, row.Status is "Pending" or "Rejected" or AppointmentStatuses.Scheduled or AppointmentStatuses.Cancelled ? row.Status : "Approved")
            : null;
    }

    public async Task<Result<BookingReceipt>> SubmitAsync(SubmitBookingRequest request, int? actor, string? role, string? ip, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct); var committed = false;
        try
        {
            var replay = await ReplayAsync(request, actor, ct);
            if (replay is not null) return Result<BookingReceipt>.Success(replay);
            var valid = await ValidateAsync(request.Intent, actor, role, ct);
            if (valid.IsFailure) return Result<BookingReceipt>.Failure(valid.Error);
            var i = request.Intent; var schedule = await ClinicScheduleReader.ReadAsync(db, ct); var duration = schedule.Schedule.DurationMinutes;
            var appointments = new AppointmentRepository(db);
            if (await appointments.GetSlotBookingCountAsync(i.AppointmentDate, i.SlotTime, ct, durationMinutes: duration) >= AppointmentSlots.MaxBookingsPerSlot)
                return Result<BookingReceipt>.Failure(Error.AppointmentSlotFull);
            if (i.PatientId.HasValue && await appointments.HasActiveAppointmentOnDateAsync(i.PatientId.Value, i.AppointmentDate, ct))
                return Result<BookingReceipt>.Failure(Error.AppointmentPatientHasActive);
            if (!i.PatientId.HasValue && await db.Appointments.AnyAsync(x => x.Source == "Online" && (x.Status == AppointmentStatuses.Scheduled || x.Status == "Pending") && x.GuestPhone == i.Phone && x.GuestFullName == i.FullName.Trim() && x.GuestDateOfBirth == i.DateOfBirth && x.AppointmentDate == i.AppointmentDate, ct))
                return Result<BookingReceipt>.Failure(new Error("APP_REQUEST_DUPLICATE", "Bạn đã có lịch hẹn trong ngày này. Mỗi người chỉ đặt 1 lịch/ngày nên không thể đặt thêm buổi khác cùng ngày. Vui lòng chọn ngày khác hoặc liên hệ phòng khám để đổi buổi khám."));
            // Do not infer ownership or return visits by matching guest names or a shared phone number.
            var returning = i.PatientId.HasValue && await db.Visits.AnyAsync(v => v.PatientId == i.PatientId && v.Status == VisitStatuses.Completed, ct);
            var row = new Appointment
            {
                Source = "Online",
                Status = AppointmentStatuses.Scheduled,
                ClientRequestId = request.ClientRequestId,
                IntentDigest = Digest(i, actor),
                GuestFullName = i.FullName.Trim(),
                GuestPhone = i.Phone,
                GuestDateOfBirth = i.DateOfBirth,
                GuestGender = i.Gender,
                GuestEmail = string.IsNullOrWhiteSpace(i.Email) ? null : i.Email.Trim(),
                Notes = string.IsNullOrWhiteSpace(i.Notes) ? null : i.Notes.Trim(),
                AppointmentDate = i.AppointmentDate,
                SlotTime = i.SlotTime,
                SlotDurationMinutes = duration,
                PatientId = i.PatientId,
                SubmittedByUserId = actor,
                IsReturning = returning,
                Version = 1,
                CreatedAt = clock.UtcNow
            };
            db.Appointments.Add(row); await db.SaveChangesAsync(ct);
            db.AuditLogs.Add(new AuditLog { UserId = actor, EntityType = "BookingRequest", EntityId = row.AppointmentId, Action = "MOD_APP_REQUEST_SUBMITTED", IpAddress = ip, CreatedAt = clock.UtcNow, Detail = JsonSerializer.Serialize(new { version = 3, phoneVerified = false, verifiedProfile = i.PatientId.HasValue, directScheduled = true, decision = "DL-385" }) });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); committed = true;
            return Result<BookingReceipt>.Success(new(row.ClientRequestId!.Value, row.Status));
        }
        catch (Exception e) when (PostgresConflictDetector.IsConcurrencyOrWriteConflict(e)) { return Conflict<BookingReceipt>(); }
        finally { if (!committed) db.ChangeTracker.Clear(); }
    }

    public async Task<Result<PagedResult<BookingRequestRow>>> ListAsync(int actor, string role, int page, CancellationToken ct)
    {
        if (!await Staff(actor, role, ct)) return Result<PagedResult<BookingRequestRow>>.Failure(Error.Forbidden);
        await BookingRequestAutoRejector.RejectExpiredPendingAsync(db, clock, ct);
        var q = db.Appointments.AsNoTracking().Where(x => x.Source == "Online" && x.Status == "Pending"); var count = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.AppointmentId).Skip((page - 1) * 20).Take(20)
            .Select(x => new BookingRequestRow(x.AppointmentId, x.GuestFullName ?? "", x.GuestPhone ?? "", x.GuestDateOfBirth ?? default, x.AppointmentDate, x.SlotTime, x.SlotDurationMinutes, x.Notes, x.IsReturning, x.CreatedAt, x.Version)).ToListAsync(ct);
        return Result<PagedResult<BookingRequestRow>>.Success(PagedResult<BookingRequestRow>.Create(items, count, page, 20));
    }

    public async Task<Result<bool>> RejectAsync(int id, int actor, string role, RejectBookingRequest request, string? ip, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct); var committed = false;
        try
        {
            if (!await Staff(actor, role, ct)) return Result<bool>.Failure(Error.Forbidden);
            var row = await db.Appointments.SingleOrDefaultAsync(x => x.AppointmentId == id && x.Source == "Online", ct);
            if (row is null) return Result<bool>.Failure(Error.NotFound);
            if (row.Status != "Pending" || row.Version != request.ExpectedVersion) return Conflict<bool>();
            row.Status = "Rejected"; row.RejectionReason = request.Reason.Trim(); row.ReviewedByUserId = actor; row.UpdatedAt = clock.UtcNow; row.Version++;
            db.AuditLogs.Add(new AuditLog { UserId = actor, EntityType = "BookingRequest", EntityId = id, Action = "MOD_APP_REQUEST_REJECTED", IpAddress = ip, CreatedAt = clock.UtcNow, Detail = JsonSerializer.Serialize(new { version = row.Version, reasonProvided = true }) });
            await db.SaveChangesAsync(ct); await tx.CommitAsync(ct); committed = true; return Result<bool>.Success(true);
        }
        catch (Exception e) when (PostgresConflictDetector.IsConcurrencyOrWriteConflict(e)) { return Conflict<bool>(); }
        finally { if (!committed) db.ChangeTracker.Clear(); }
    }

    private static Result<T> Conflict<T>() => Result<T>.Failure(new Error("APP_REQUEST_CONFLICT", "Yêu cầu hoặc chỗ hẹn vừa thay đổi. Tải lại để đối chiếu."));
}
