using Microsoft.Extensions.Caching.Memory;

namespace Dental.Api.Features.MOD_PAT;

public sealed class PatientPreExamChanges : IDisposable
{
    private static readonly TimeSpan WaitTime = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan RevisionLifetime = TimeSpan.FromMinutes(5);
    private readonly MemoryCache patients = new(new MemoryCacheOptions());
    private readonly object gate = new();

    public async Task<Guid> WaitAsync(int patientId, Guid? after, CancellationToken ct)
    {
        Revision current;
        lock (gate)
        {
            current = patients.GetOrCreate(patientId, entry =>
            {
                entry.SlidingExpiration = RevisionLifetime;
                return new Revision();
            })!;
        }
        if (current.Id != after) return current.Id;

        try { return await current.Next.Task.WaitAsync(WaitTime, ct); }
        catch (TimeoutException) { return current.Id; }
    }

    public void Notify(int patientId)
    {
        lock (gate)
        {
            if (!patients.TryGetValue<Revision>(patientId, out var current) || current is null) return;
            var next = new Revision();
            patients.Set(patientId, next, new MemoryCacheEntryOptions { SlidingExpiration = RevisionLifetime });
            current.Next.TrySetResult(next.Id);
        }
    }

    public void Dispose() => patients.Dispose();

    private sealed class Revision
    {
        public Guid Id { get; } = Guid.NewGuid();
        public TaskCompletionSource<Guid> Next { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
