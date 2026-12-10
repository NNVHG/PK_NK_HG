using Dental.Domain.Entities;
using Dental.Domain.Enums;

namespace Dental.Application.Interfaces;

public sealed record OvernightVisit(int QueueEntryId, int VisitId, string PatientName, DateOnly QueueDate);
public sealed record UnfinishedDentistVisit(int VisitId, int PatientId, string PatientName, int? QueueEntryId,
    DateOnly? QueueDate, int? QueueNumber, QueueStatus? QueueStatus, DateTime? StartedAt,
    string? PatientCode = null, int? DentistId = null, string? RoomName = null, bool IsLocked = false);
public interface IQueueRepository
{
    Task<List<UnfinishedDentistVisit>> GetUnfinishedVisitsAsync(int dentistId, CancellationToken ct);
    Task<IReadOnlyList<Dental.Application.Features.Queue.DTOs.QueueDentistLocation>> GetDentistLocationsAsync(
        IReadOnlyCollection<int> dentistIds, CancellationToken ct = default);
    Task<IReadOnlyList<QueueEntry>> GetExpiredUnstartedAsync(DateOnly lastExpiredDate, CancellationToken ct = default);
    Task<List<OvernightVisit>> GetOvernightVisitsAsync(int dentistId, DateOnly today, CancellationToken ct);
    Task AddAsync(QueueEntry entry, CancellationToken ct = default);
    Task<QueueEntry?> GetByIdAsync(int queueEntryId, CancellationToken ct = default);
    Task<int> GetNextQueueNumberAsync(DateOnly date, CancellationToken ct = default);
    Task<IReadOnlyList<QueueEntry>> GetOpenQueueEntriesForPatientAsync(int patientId, CancellationToken ct = default);
    Task<IReadOnlyList<QueueEntry>> GetOpenQueueEntriesForPatientsAsync(int[] patientIds, CancellationToken ct = default);
    Task<(IReadOnlyList<QueueEntry> Items, int TotalCount)> GetTodayQueueAsync(
        DateOnly date,
        QueueStatus? status,
        int? dentistId,
        int page,
        int pageSize,
        CancellationToken ct = default);
    Task<QueueEntry?> GetNextWaitingEntryAsync(DateOnly date, int? dentistId, CancellationToken ct = default, bool assignedOnly = false);
    Task<bool> HasCallingForDentistAsync(DateOnly date, int dentistId, CancellationToken ct = default, int? excludedQueueEntryId = null);
    Task<IReadOnlyList<QueueStatusHistory>> GetActivePublicCallsAsync(
        DateOnly date, DateTime windowStartUtc, DateTime utcNow, CancellationToken ct = default);
    Task AddStatusHistoryAsync(QueueStatusHistory history, CancellationToken ct = default);
    Task<IReadOnlyList<QueueStatusHistory>> GetStatusHistoriesAsync(int queueEntryId, CancellationToken ct = default);
}
