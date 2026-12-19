using Dental.Domain.Entities;
using Dental.Application.Features.MOD_MST.Services;

namespace Dental.Application.Interfaces;

public interface IAppointmentRepository
{
    Task AddAsync(Appointment appointment, CancellationToken ct = default);
    Task<Appointment?> GetByIdAsync(int appointmentId, CancellationToken ct = default);
    Task<ScheduleSnapshot?> GetScheduleAsync(CancellationToken ct = default);
    Task<int> GetSlotBookingCountAsync(DateOnly date, TimeOnly slotTime, CancellationToken ct = default, int? excludedId = null, int? durationMinutes = null);
    Task<bool> HasActiveAppointmentOnDateAsync(int patientId, DateOnly date, CancellationToken ct = default, int? excludedId = null);
    Task<bool> HasPendingOnlineRequestAsync(string phone, string fullName, DateOnly dateOfBirth, DateOnly date, CancellationToken ct = default);
    Task<IReadOnlyList<Appointment>> GetOnlineAppointmentsForCleanupAsync(DateOnly maxExpiredAppointmentDate, CancellationToken ct = default);
    Task<bool> HasCompletedVisitForPatientAsync(int patientId, CancellationToken ct = default);
    Task<(IReadOnlyList<Appointment> Items, int TotalCount)> GetAppointmentsAsync(
        DateOnly? date,
        int? patientId,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default,
        int? ownerUserId = null,
        bool includeUnlinked = false);
    Task<(IReadOnlyList<Appointment> Items, int TotalCount)> GetAppointmentsInRangeAsync(
        DateOnly? fromDate,
        DateOnly? toDate,
        int? patientId,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default,
        int? ownerUserId = null,
        bool includeUnlinked = false);
}
