using System.Data;
using Dental.Application.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Dental.Infrastructure.Data;

public static class SerializableTransactionHelper
{
    /// <summary>
    /// Executes an operation in an IsolationLevel.Serializable transaction.
    /// Commits only when the callback returns Result&lt;T&gt;.IsSuccess; leaves uncommitted transactions
    /// to roll back on disposal and clears ChangeTracker whenever the transaction did not commit.
    /// </summary>
    public static Task<Result<T>> ExecuteSerializableResultAsync<T>(
        this DentalDbContext db,
        Func<CancellationToken, Task<Result<T>>> operation,
        Error conflictError,
        Func<Exception, bool>? isConflict = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(conflictError);

        return ExecuteSerializableResultCoreAsync(
            cancellationToken => db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken),
            () => db.ChangeTracker.Clear(),
            operation,
            conflictError,
            isConflict,
            ct);
    }

    public static async Task<Result<T>> ExecuteSerializableResultCoreAsync<T>(
        Func<CancellationToken, Task<IDbContextTransaction>> beginTransaction,
        Action clearChangeTracker,
        Func<CancellationToken, Task<Result<T>>> operation,
        Error conflictError,
        Func<Exception, bool>? isConflict = null,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(beginTransaction);
        ArgumentNullException.ThrowIfNull(clearChangeTracker);
        ArgumentNullException.ThrowIfNull(operation);
        ArgumentNullException.ThrowIfNull(conflictError);

        var conflictPredicate = isConflict ?? PostgresConflictDetector.IsConcurrencyOrWriteConflict;
        await using var tx = await beginTransaction(ct);
        var committed = false;
        try
        {
            var result = await operation(ct);
            if (result.IsSuccess)
            {
                await tx.CommitAsync(ct);
                committed = true;
            }

            return result;
        }
        catch (Exception error) when (conflictPredicate(error))
        {
            return Result<T>.Failure(conflictError);
        }
        finally
        {
            if (!committed)
                clearChangeTracker();
        }
    }
}
