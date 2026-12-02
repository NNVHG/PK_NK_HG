using System.Data;
using System.Globalization;
using System.Text.Json;
using Dental.Application.Common;
using Dental.Application.Features.MOD_APP;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dental.Infrastructure.Services;

public static class BookingRequestAutoRejector
{
    public static async Task<int> RejectExpiredPendingAsync(
        DentalDbContext db,
        VietnamClock clock,
        CancellationToken ct)
    {
        var today = clock.Today;
        var cutoff = BookingRequestExpiryRules.LastExpiredAppointmentDate(today);
        var hasExpired = await db.Appointments
            .AsNoTracking()
            .AnyAsync(a => a.Source == "Online" && (a.Status == "Pending" || a.Status == AppointmentStatuses.Scheduled) && a.AppointmentDate <= cutoff, ct);
        if (!hasExpired) return 0;

        if (db.Database.CurrentTransaction is not null)
        {
            return await ExecuteBatchAsync(db, clock, today, cutoff, ct);
        }

        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var committed = false;
        try
        {
            var count = await ExecuteBatchAsync(db, clock, today, cutoff, ct);
            await tx.CommitAsync(ct);
            committed = true;
            return count;
        }
        catch (Exception e) when (IsConflict(e))
        {
            return 0;
        }
        finally
        {
            if (!committed) db.ChangeTracker.Clear();
        }
    }

    private static async Task<int> ExecuteBatchAsync(
        DentalDbContext db,
        VietnamClock clock,
        DateOnly today,
        DateOnly cutoff,
        CancellationToken ct)
    {
        var rows = await db.Appointments
            .Where(a => a.Source == "Online" && (a.Status == "Pending" || a.Status == AppointmentStatuses.Scheduled) && a.AppointmentDate <= cutoff)
            .OrderBy(a => a.AppointmentId)
            .ToListAsync(ct);
        if (rows.Count == 0) return 0;

        var utcNow = clock.UtcNow;
        var rejected = 0;
        foreach (var row in rows)
        {
            if (!BookingRequestExpiryRules.IsExpiredAfterGraceWindow(row.AppointmentDate, today))
                continue;

            BookingRequestExpiryRules.RejectAsNoShow(row, utcNow);
            db.AuditLogs.Add(new AuditLog
            {
                UserId = null,
                EntityType = "BookingRequest",
                EntityId = row.AppointmentId,
                Action = BookingRequestExpiryRules.AutoRejectedAuditAction,
                IpAddress = null,
                CreatedAt = utcNow,
                Detail = JsonSerializer.Serialize(new
                {
                    version = row.Version,
                    reason = BookingRequestExpiryRules.AutoRejectReason,
                    originalDate = row.AppointmentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    graceDays = BookingRequestExpiryRules.MaxGraceDays,
                    source = "OnDemand"
                })
            });
            rejected++;
        }

        if (rejected > 0)
            await db.SaveChangesAsync(ct);

        return rejected;
    }

    private static bool IsConflict(Exception e)
    {
        for (Exception? x = e; x is not null; x = x.InnerException)
            if (x is DbUpdateConcurrencyException || x is PostgresException { SqlState: "40001" or "40P01" or "23505" })
                return true;
        return false;
    }
}
