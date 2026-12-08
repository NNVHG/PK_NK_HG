using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Dental.Infrastructure.Data;

public static class PostgresConflictDetector
{
    public const string SerializationFailure = PostgresErrorCodes.SerializationFailure;
    public const string DeadlockDetected = PostgresErrorCodes.DeadlockDetected;
    public const string UniqueViolation = PostgresErrorCodes.UniqueViolation;

    /// <summary>
    /// Matches DbUpdateConcurrencyException or PostgresException with SQLSTATE 40001, 40P01, or 23505.
    /// </summary>
    public static bool IsConcurrencyOrWriteConflict(Exception? error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException
                or PostgresException { SqlState: SerializationFailure or DeadlockDetected or UniqueViolation })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Matches PostgresException with SQLSTATE 40001, 40P01, or 23505 only (excludes DbUpdateConcurrencyException).
    /// </summary>
    public static bool IsPostgresWriteConflict(Exception? error)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is PostgresException { SqlState: SerializationFailure or DeadlockDetected or UniqueViolation })
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Matches when GetBaseException() itself is a PostgresException with SQLSTATE 40001, 40P01, or 23505
    /// (preserves AggregateException.GetBaseException() semantics when multiple inner exceptions are present).
    /// </summary>
    public static bool IsBasePostgresWriteConflict(Exception? error)
        => error?.GetBaseException() is PostgresException
        {
            SqlState: SerializationFailure or DeadlockDetected or UniqueViolation,
        };

    /// <summary>
    /// Matches DbUpdateConcurrencyException or PostgresException with SQLSTATE 40001 or 40P01 only (excludes 23505).
    /// </summary>
    public static bool IsConcurrencyOrSerializationConflict(Exception? error)
        => IsConcurrencyOrConstraintConflict(error);

    /// <summary>
    /// Matches DbUpdateConcurrencyException, PostgresException 40001/40P01, or PostgresException 23505 whose ConstraintName is in uniqueConstraintNames (Ordinal).
    /// </summary>
    public static bool IsConcurrencyOrConstraintConflict(
        Exception? error,
        params ReadOnlySpan<string> uniqueConstraintNames)
    {
        for (Exception? current = error; current is not null; current = current.InnerException)
        {
            if (current is DbUpdateConcurrencyException
                or PostgresException { SqlState: SerializationFailure or DeadlockDetected })
            {
                return true;
            }

            if (current is PostgresException { SqlState: UniqueViolation, ConstraintName: string constraintName }
                && ContainsConstraint(uniqueConstraintNames, constraintName))
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsConstraint(ReadOnlySpan<string> constraintNames, string constraintName)
    {
        foreach (var expected in constraintNames)
        {
            if (string.Equals(constraintName, expected, StringComparison.Ordinal))
                return true;
        }

        return false;
    }
}
