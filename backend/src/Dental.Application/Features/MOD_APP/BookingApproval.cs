using Dental.Application.Common;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using FluentValidation;

namespace Dental.Application.Features.MOD_APP;

public sealed record BookingApprovalPatient(int PatientId, string FullName, DateOnly DateOfBirth, bool CanSelect);
public sealed record BookingApprovalAccount(int UserId, string FullName);
public sealed record BookingApprovalResult(
    int AppointmentId,
    int PatientId,
    bool CreatedAccount,
    bool RequiresPhoneActivation,
    DateOnly? AppointmentDate = null,
    TimeOnly? SlotTime = null);
public sealed record BookingApprovalContext(
    int Id,
    int Version,
    string Status,
    string FullName,
    string Phone,
    DateOnly DateOfBirth,
    string Gender,
    DateOnly AppointmentDate,
    TimeOnly SlotTime,
    int SlotDurationMinutes,
    int? VerifiedPatientId,
    BookingApprovalAccount? Account,
    BookingApprovalPatient[] Patients,
    bool RequiresCounterConfirmation,
    string? BlockReason,
    string ReviewStamp,
    BookingApprovalResult? Result,
    string? Notes = null,
    bool IsChildPatient = false,
    DateOnly? EffectiveAppointmentDate = null,
    string? EffectiveSession = null,
    bool IsDateAdjustedToToday = false,
    bool CanMorning = true,
    bool CanAfternoon = true);
public sealed record ApproveBookingRequest(
    int ExpectedVersion,
    string ReviewStamp,
    int? PatientId,
    bool ConfirmedNewPatient,
    bool ConfirmedAtCounter,
    bool Confirmed,
    string? Session = null);

public static class BookingRequestExpiryRules
{
    public const int MaxGraceDays = 7;
    public const string AutoRejectReason = "Không đến khám";
    public const string AutoRejectedAuditAction = "MOD_APP_REQUEST_AUTO_REJECTED";
    public const string SessionMorning = "morning";
    public const string SessionAfternoon = "afternoon";

    public static DateOnly LastExpiredAppointmentDate(DateOnly today)
        => today.AddDays(-MaxGraceDays - 1);

    public static bool IsExpiredAfterGraceWindow(DateOnly appointmentDate, DateOnly today)
        => appointmentDate < today.AddDays(-MaxGraceDays);

    public static DateOnly ResolveEffectiveDate(DateOnly appointmentDate, DateOnly today)
        => appointmentDate < today ? today : appointmentDate;

    public static string GetSession(TimeOnly slot)
        => slot < new TimeOnly(12, 0) ? SessionMorning : SessionAfternoon;

    public static string ResolveDefaultSession(
        DateOnly originalDate,
        TimeOnly originalSlot,
        DateTime vietnamNow,
        bool canMorning,
        bool canAfternoon)
    {
        var today = DateOnly.FromDateTime(vietnamNow);
        var nowTime = TimeOnly.FromDateTime(vietnamNow);
        var currentSession = GetSession(nowTime);

        string preferred;
        if (originalDate < today)
        {
            preferred = currentSession;
        }
        else if (originalDate == today && GetSession(originalSlot) == SessionMorning && nowTime >= new TimeOnly(12, 0))
        {
            preferred = SessionAfternoon;
        }
        else
        {
            preferred = GetSession(originalSlot);
        }

        if (preferred == SessionMorning && !canMorning && canAfternoon) return SessionAfternoon;
        if (preferred == SessionAfternoon && !canAfternoon && canMorning) return SessionMorning;
        return preferred;
    }

    public static void RejectAsNoShow(Appointment row, DateTime utcNow)
    {
        if (row.Status == AppointmentStatuses.Scheduled)
        {
            row.Status = AppointmentStatuses.Cancelled;
            var tag = $"[Tự động hủy: {AutoRejectReason}]";
            var combined = string.IsNullOrWhiteSpace(row.Notes) ? tag : $"{row.Notes.Trim()} {tag}";
            row.Notes = combined.Length <= 500 ? combined : combined[..500];
        }
        else
        {
            row.Status = "Rejected";
        }

        row.RejectionReason = AutoRejectReason;
        row.ReviewedByUserId = null;
        row.UpdatedAt = utcNow;
        row.Version++;
    }
}

public static class BookingApprovalPolicy
{
    public static bool IsCandidateSelectable(
        DateOnly requestDateOfBirth,
        DateOnly candidateDateOfBirth,
        bool candidateIsActive,
        int? candidateUserId,
        int? verifiedPatientId,
        int? accountUserId,
        int candidatePatientId,
        DateOnly today)
    {
        if (!candidateIsActive) return false;
        var requestIsChild = PatientAccountAge.IsUnderMinimumAge(requestDateOfBirth, today);
        var candidateIsChild = PatientAccountAge.IsUnderMinimumAge(candidateDateOfBirth, today);
        if (requestIsChild != candidateIsChild) return false;
        if (requestIsChild && candidateUserId.HasValue) return false;
        if (verifiedPatientId.HasValue && (candidateUserId != accountUserId || candidatePatientId != verifiedPatientId.Value))
            return false;
        return true;
    }
}

public interface IBookingApprovalRepository
{
    Task<Result<BookingApprovalContext>> ReadAsync(int id, int actor, string role, CancellationToken ct);
    Task<Result<BookingApprovalResult>> ApproveAsync(int id, int actor, string role, ApproveBookingRequest request, string? ip, CancellationToken ct);
}
public sealed class ApproveBookingRequestValidator : AbstractValidator<ApproveBookingRequest>
{
    public ApproveBookingRequestValidator()
    {
        RuleFor(x => x.ExpectedVersion).GreaterThan(0).LessThan(int.MaxValue);
        RuleFor(x => x.ReviewStamp).NotEmpty().Length(64).Matches("^[A-F0-9]{64}$");
        RuleFor(x => x.PatientId).GreaterThan(0).When(x => x.PatientId.HasValue);
        RuleFor(x => x.Confirmed).Equal(true);
        RuleFor(x => x.ConfirmedNewPatient).Equal(true).When(x => !x.PatientId.HasValue);
        RuleFor(x => x.ConfirmedNewPatient).Equal(false).When(x => x.PatientId.HasValue);
        RuleFor(x => x.Session).Must(s => s is null or BookingRequestExpiryRules.SessionMorning or BookingRequestExpiryRules.SessionAfternoon);
    }
}
public sealed class BookingApprovalService(IBookingApprovalRepository repository)
{
    private static bool Allowed(int actor, string? role) => actor > 0 && role is RoleCodes.Admin or RoleCodes.Receptionist;
    public Task<Result<BookingApprovalContext>> ReadAsync(int id, int actor, string? role, CancellationToken ct = default)
        => !Allowed(actor, role) ? Task.FromResult(Result<BookingApprovalContext>.Failure(Error.Forbidden))
        : id < 1 ? Task.FromResult(Result<BookingApprovalContext>.Failure(Error.Validation))
        : repository.ReadAsync(id, actor, role!, ct);
    public Task<Result<BookingApprovalResult>> ApproveAsync(int id, int actor, string? role, ApproveBookingRequest request, string? ip, CancellationToken ct = default)
        => !Allowed(actor, role) ? Task.FromResult(Result<BookingApprovalResult>.Failure(Error.Forbidden))
        : id < 1 || !new ApproveBookingRequestValidator().Validate(request).IsValid
            ? Task.FromResult(Result<BookingApprovalResult>.Failure(Error.Validation))
            : repository.ApproveAsync(id, actor, role!, request, ip, ct);
}
