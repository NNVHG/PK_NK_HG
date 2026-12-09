using Dental.Application.Common;
using Dental.Domain.Constants;
using FluentValidation;
namespace Dental.Application.Features.MOD_APP;

public sealed record BookingIntent(string FullName,string Phone,DateOnly DateOfBirth,string Gender,string? Email,
    DateOnly AppointmentDate,TimeOnly SlotTime,int? DentistId,string? Notes,string ScheduleRevision,int? PatientId=null);
public sealed record SubmitBookingRequest(BookingIntent Intent,Guid ClientRequestId,bool Confirmed);
public sealed record BookingReceipt(Guid RequestId,string Status);
public sealed record PublicBookingCatalog(string Today,string[] Slots,int DurationMinutes,string Revision);
public sealed record BookingRequestRow(int Id,string FullName,string Phone,DateOnly DateOfBirth,DateOnly AppointmentDate,
    TimeOnly SlotTime,int SlotDurationMinutes,string? Notes,bool IsReturning,DateTime CreatedAt,int Version);
public sealed record RejectBookingRequest(int ExpectedVersion,string Reason,bool Confirmed);
public interface IBookingRequestRepository
{
    Task<PublicBookingCatalog> CatalogAsync(CancellationToken ct);
    Task<Result<bool>> ValidateAsync(BookingIntent intent,int? actor,string? role,CancellationToken ct);
    Task<BookingReceipt?> ReplayAsync(SubmitBookingRequest request,int? actor,CancellationToken ct);
    Task<Result<BookingReceipt>> SubmitAsync(SubmitBookingRequest request,int? actor,string? role,string? ip,CancellationToken ct);
    Task<Result<PagedResult<BookingRequestRow>>> ListAsync(int actor,string role,int page,CancellationToken ct);
    Task<Result<bool>> RejectAsync(int id,int actor,string role,RejectBookingRequest request,string? ip,CancellationToken ct);
}
public sealed class BookingIntentValidator:AbstractValidator<BookingIntent>
{
    public BookingIntentValidator(VietnamClock clock)
    {
        RuleFor(x=>x.FullName).NotEmpty().MaximumLength(100).Must(x=>x is not null&&!x.Contains('\0'));
        RuleFor(x=>x.Phone).NotEmpty().Length(10).Matches("^0[0-9]{9}$");
        RuleFor(x=>x.DateOfBirth).Must(d=>d!=default&&d<=clock.Today&&d>=clock.Today.AddYears(-120));
        RuleFor(x=>x.Gender).Must(x=>x is "Male" or "Female" or "Other");
        RuleFor(x=>x.Email).MaximumLength(100).EmailAddress().When(x=>!string.IsNullOrEmpty(x.Email));
        RuleFor(x=>x.Notes).MaximumLength(500).Must(x=>x is null||!x.Contains('\0'));
        RuleFor(x=>x.AppointmentDate).Must(d=>d>=clock.Today);
        RuleFor(x=>x.SlotTime).Must(t=>t.Ticks%TimeSpan.TicksPerMinute==0);
        RuleFor(x=>x.DentistId).Null().WithMessage("Khách không chọn nha sĩ khi đặt lịch; phòng khám sẽ điều phối khi tiếp đón.");
        RuleFor(x=>x.PatientId).GreaterThan(0).When(x=>x.PatientId.HasValue);
        RuleFor(x=>x.ScheduleRevision).NotEmpty().Length(64).Matches("^[A-F0-9]{64}$");
        RuleFor(x => x.Notes)
            .Must(HasGuardianInfo)
            .When(x => !x.PatientId.HasValue && PatientAccountAge.IsUnderMinimumAge(x.DateOfBirth, clock.Today))
            .WithMessage("Bệnh nhân dưới 14 tuổi phải có thông tin người giám hộ trong ghi chú ([Giám hộ: Họ tên - Quan hệ]).");
    }

    private static bool HasGuardianInfo(string? notes)
    {
        if (string.IsNullOrWhiteSpace(notes))
            return false;
        var match = System.Text.RegularExpressions.Regex.Match(notes, @"\[Giám hộ:\s*([^\]]+)\]");
        return match.Success && !string.IsNullOrWhiteSpace(match.Groups[1].Value);
    }
}
public sealed class BookingRequestService(IBookingRequestRepository repository,VietnamClock clock)
{
    private bool Valid(BookingIntent? intent)=>intent is not null&&new BookingIntentValidator(clock).Validate(intent).IsValid;
    public Task<PublicBookingCatalog> CatalogAsync(CancellationToken ct=default)=>repository.CatalogAsync(ct);
    public async Task<Result<BookingReceipt>> SubmitAsync(SubmitBookingRequest request,int? actor,string? role,string? ip,CancellationToken ct=default)
    {
        if(!Valid(request.Intent)||!request.Confirmed||request.ClientRequestId==Guid.Empty)return Result<BookingReceipt>.Failure(Error.Validation);
        var replay=await repository.ReplayAsync(request,actor,ct);
        if(replay is not null)return Result<BookingReceipt>.Success(replay);
        if (request.Intent.AppointmentDate > AppointmentBookingWindow.LatestDate(clock.Today))
            return Result<BookingReceipt>.Failure(Error.AppointmentDateTooFar);
        return await repository.SubmitAsync(request,actor,role,ip,ct);
    }
    public Task<Result<PagedResult<BookingRequestRow>>> ListAsync(int actor,string? role,int page,CancellationToken ct=default)
        =>actor<=0||role is not(RoleCodes.Admin or RoleCodes.Receptionist)?Task.FromResult(Result<PagedResult<BookingRequestRow>>.Failure(Error.Forbidden))
        :page is <1 or >1000000?Task.FromResult(Result<PagedResult<BookingRequestRow>>.Failure(Error.Validation)):repository.ListAsync(actor,role,page,ct);
    public Task<Result<bool>> RejectAsync(int id,int actor,string? role,RejectBookingRequest request,string? ip,CancellationToken ct=default)
        =>actor<=0||role is not(RoleCodes.Admin or RoleCodes.Receptionist)?Task.FromResult(Result<bool>.Failure(Error.Forbidden))
        :id<=0||request.ExpectedVersion<1||request.ExpectedVersion==int.MaxValue||!request.Confirmed||string.IsNullOrWhiteSpace(request.Reason)||request.Reason.Length>500||request.Reason.Contains('\0')?Task.FromResult(Result<bool>.Failure(Error.Validation))
        :repository.RejectAsync(id,actor,role,request,ip,ct);
}
