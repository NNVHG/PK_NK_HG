using Dental.Application.Interfaces;
using Microsoft.EntityFrameworkCore;
using Dental.Application.Common;
using System.Data;

namespace Dental.Infrastructure.Data;

public sealed class UnitOfWork : IUnitOfWork
{
    private static readonly string[] ConcurrentUniqueConstraints =
    [
        "IX_Users_Phone",
        "IX_QueueEntries_QueueDate_QueueNumber",
        "IX_Users_WorkspaceRoomId",
        "IX_DentalDiagnoses_Code",
        "IX_Medicines_Code",
    ];
    private readonly DentalDbContext _db;

    public UnitOfWork(DentalDbContext db) => _db = db;

    public Task<int> SaveChangesAsync(CancellationToken ct = default)
        => _db.SaveChangesAsync(ct);

    public async Task<T> ExecuteSerializableTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var result = await operation(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch (Exception error)
        {
            var concurrent = PostgresConflictDetector.IsConcurrencyOrConstraintConflict(error, ConcurrentUniqueConstraints);
            try { await transaction.RollbackAsync(CancellationToken.None); }
            catch (InvalidOperationException) when (concurrent)
            {
                // PostgreSQL may already have rolled back a failed Serializable commit.
            }
            if (concurrent) throw new ConcurrentOperationException();
            throw;
        }
        finally { _db.ChangeTracker.Clear(); }
    }

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken ct = default)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(ct);
        try
        {
            var result = await operation(ct);
            await transaction.CommitAsync(ct);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }
}
