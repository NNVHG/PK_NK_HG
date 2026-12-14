using Microsoft.Extensions.Caching.Memory;

namespace Dental.Api.Features.MOD_PAT;

public sealed class PatientPreExamChanges : IDisposable
{
    public const int DefaultMaxTrackedPatients = 512;
    public const int DefaultMaxConcurrentWaiters = 24;

    private static readonly TimeSpan WaitTime = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RevisionLifetime = TimeSpan.FromMinutes(5);
    private readonly MemoryCache patients;
    private readonly SemaphoreSlim waiterSlots;
    private readonly object gate = new();

    public PatientPreExamChanges()
        : this(DefaultMaxTrackedPatients, DefaultMaxConcurrentWaiters)
    {
    }

    public PatientPreExamChanges(
        int maxTrackedPatients = DefaultMaxTrackedPatients,
        int maxConcurrentWaiters = DefaultMaxConcurrentWaiters)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxTrackedPatients);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxConcurrentWaiters);

        patients = new MemoryCache(new MemoryCacheOptions
        {
            SizeLimit = maxTrackedPatients,
            CompactionPercentage = 0.25
        });
        waiterSlots = new SemaphoreSlim(maxConcurrentWaiters, maxConcurrentWaiters);
    }

    public int TrackedPatientCount => patients.Count;

    public async Task<Guid> WaitAsync(int patientId, Guid? after, CancellationToken ct)
    {
        return await TryWaitAsync(patientId, after, ct)
            ?? throw new InvalidOperationException("Concurrent pre-exam waiter limit reached.");
    }

    public async Task<Guid?> TryWaitAsync(int patientId, Guid? after, CancellationToken ct)
    {
        Revision current;
        lock (gate)
        {
            current = patients.GetOrCreate(patientId, entry =>
            {
                entry.SlidingExpiration = RevisionLifetime;
                entry.Size = 1;
                return new Revision();
            })!;
        }
        if (current.Id != after) return current.Id;

        if (!waiterSlots.Wait(0))
        {
            return null;
        }

        try
        {
            return await current.Next.Task.WaitAsync(WaitTime, ct);
        }
        catch (TimeoutException)
        {
            return current.Id;
        }
        finally
        {
            waiterSlots.Release();
        }
    }

    public void Notify(int patientId)
    {
        lock (gate)
        {
            if (!patients.TryGetValue<Revision>(patientId, out var current) || current is null) return;
            var next = new Revision();
            patients.Set(patientId, next, new MemoryCacheEntryOptions
            {
                SlidingExpiration = RevisionLifetime,
                Size = 1
            });
            current.Next.TrySetResult(next.Id);
        }
    }

    public void Dispose()
    {
        patients.Dispose();
        waiterSlots.Dispose();
    }

    private sealed class Revision
    {
        public Guid Id { get; } = Guid.NewGuid();
        public TaskCompletionSource<Guid> Next { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
