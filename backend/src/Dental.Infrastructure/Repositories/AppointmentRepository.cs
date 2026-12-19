using Dental.Application.Interfaces;
using Dental.Domain.Constants;
using Dental.Application.Features.MOD_APP;
using Dental.Domain.Entities;
using Dental.Domain.Services;
using Dental.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Dental.Application.Features.MOD_MST.Services;
using Dental.Infrastructure.Services;

namespace Dental.Infrastructure.Repositories;

public sealed class AppointmentRepository : IAppointmentRepository
{
    private readonly DentalDbContext _db;

    public AppointmentRepository(DentalDbContext db) => _db = db;

    public async Task AddAsync(Appointment appointment, CancellationToken ct = default)
        => await _db.Appointments.AddAsync(appointment, ct);

    public Task<Appointment?> GetByIdAsync(int appointmentId, CancellationToken ct = default)
        => _db.Appointments
            .Include(a => a.Patient!)
                .ThenInclude(p => p.User)
            .Include(a => a.CreatedByUser)
            .FirstOrDefaultAsync(a => a.AppointmentId == appointmentId && a.Status != "Pending" && a.Status != "Rejected", ct);

    public async Task<ScheduleSnapshot?> GetScheduleAsync(CancellationToken ct = default) => await ClinicScheduleReader.ReadAsync(_db, ct);

    private IQueryable<Appointment> Nearby(DateOnly date, int? excludedId)
    {
        var first = DateOnly.FromDayNumber(Math.Max(DateOnly.MinValue.DayNumber, date.DayNumber - 1));
        var last = DateOnly.FromDayNumber(Math.Min(DateOnly.MaxValue.DayNumber, date.DayNumber + 1));
        return _db.Appointments.AsNoTracking().Where(a => a.AppointmentDate >= first && a.AppointmentDate <= last &&
            (a.Status == AppointmentStatuses.Scheduled || a.Status == "Pending") &&
            (!excludedId.HasValue || a.AppointmentId != excludedId.Value));
    }

    public async Task<int> GetSlotBookingCountAsync(DateOnly date, TimeOnly slotTime, CancellationToken ct = default, int? excludedId = null, int? durationMinutes = null)
    {
        var held = await Nearby(date, excludedId).ToArrayAsync(ct);
        return BookingOccupancy.Peak(held, date, slotTime, durationMinutes ?? 30);
    }

    public async Task<bool> HasActiveAppointmentOnDateAsync(int patientId, DateOnly date, CancellationToken ct = default, int? excludedId = null)
        => await _db.Appointments.AnyAsync(a => a.PatientId == patientId &&
            a.AppointmentDate == date &&
            (a.Status == AppointmentStatuses.Scheduled || a.Status == "Pending") &&
            (!excludedId.HasValue || a.AppointmentId != excludedId.Value), ct);

    public Task<bool> HasPendingOnlineRequestAsync(string phone, string fullName, DateOnly dateOfBirth, DateOnly date, CancellationToken ct = default)
        => _db.Appointments.AnyAsync(a => a.Source == "Online" &&
            (a.Status == AppointmentStatuses.Scheduled || a.Status == "Pending") &&
            a.GuestPhone == phone &&
            a.GuestFullName == fullName &&
            a.GuestDateOfBirth == dateOfBirth &&
            a.AppointmentDate == date, ct);

    public async Task<IReadOnlyList<Appointment>> GetOnlineAppointmentsForCleanupAsync(DateOnly maxExpiredAppointmentDate, CancellationToken ct = default)
        => await _db.Appointments
            .Where(a => a.Source == "Online" &&
                (a.Status == "Pending" ||
                 a.Status == AppointmentStatuses.Scheduled && a.AppointmentDate <= maxExpiredAppointmentDate))
            .OrderBy(a => a.AppointmentId)
            .ToListAsync(ct);

    public Task<bool> HasCompletedVisitForPatientAsync(int patientId, CancellationToken ct = default)
        => _db.Visits.AnyAsync(v => v.PatientId == patientId && v.Status == VisitStatuses.Completed, ct);

    private IQueryable<Appointment> BuildAppointmentsQuery(
        int? patientId,
        string? status,
        int? ownerUserId,
        bool includeUnlinked)
    {
        var query = _db.Appointments
            .AsNoTracking()
            .Include(a => a.Patient!)
                .ThenInclude(p => p.User)
            .Include(a => a.CreatedByUser)
            .Where(a => a.Status != "Pending" && a.Status != "Rejected");

        if (!includeUnlinked)
            query = query.Where(a => a.PatientId.HasValue);

        if (ownerUserId.HasValue)
            query = query.Where(a => a.Patient != null && (
                a.Patient.UserId == ownerUserId.Value ||
                _db.PatientGuardians.Any(g =>
                    g.IsActive &&
                    g.WardPatientId == a.PatientId &&
                    g.WardPatient != null &&
                    g.WardPatient.IsActive &&
                    g.GuardianPatient != null &&
                    g.GuardianPatient.IsActive &&
                    g.GuardianPatient.UserId == ownerUserId.Value &&
                    g.GuardianPatient.User != null &&
                    g.GuardianPatient.User.IsActive)));

        if (patientId.HasValue)
            query = query.Where(a => a.PatientId == patientId.Value);

        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(a => a.Status == status);

        return query;
    }

    public async Task<(IReadOnlyList<Appointment> Items, int TotalCount)> GetAppointmentsAsync(
        DateOnly? date,
        int? patientId,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default,
        int? ownerUserId = null,
        bool includeUnlinked = false)
    {
        var query = BuildAppointmentsQuery(patientId, status, ownerUserId, includeUnlinked);

        if (date.HasValue)
            query = query.Where(a => a.AppointmentDate == date.Value);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.AppointmentId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }

    public async Task<(IReadOnlyList<Appointment> Items, int TotalCount)> GetAppointmentsInRangeAsync(
        DateOnly? fromDate,
        DateOnly? toDate,
        int? patientId,
        string? status,
        int page,
        int pageSize,
        CancellationToken ct = default,
        int? ownerUserId = null,
        bool includeUnlinked = false)
    {
        var query = BuildAppointmentsQuery(patientId, status, ownerUserId, includeUnlinked);

        if (fromDate.HasValue)
            query = query.Where(a => a.AppointmentDate >= fromDate.Value);

        if (toDate.HasValue)
            query = query.Where(a => a.AppointmentDate <= toDate.Value);

        var totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderBy(a => a.AppointmentDate)
            .ThenBy(a => a.SlotTime)
            .ThenBy(a => a.AppointmentId)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return (items, totalCount);
    }
}
