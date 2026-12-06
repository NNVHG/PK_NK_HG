using Dental.Application.Features.MOD_BIL.Services;
using Microsoft.Extensions.Caching.Memory;

namespace Dental.Api.Features.MOD_BIL;

/// <summary>Temporary Sandbox state, scoped to the Development process.</summary>
public sealed class VnpaySandboxAttemptCache : IVnpaySandboxAttempts, IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 512 });

    public bool TryAdd(VnpaySandboxAttempt attempt)
    {
        cache.Set(attempt.Reference, new Entry(attempt), new MemoryCacheEntryOptions
        {
            Size = 1,
            AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(2)
        });
        return cache.TryGetValue<Entry>(attempt.Reference, out _);
    }

    public VnpaySandboxAttempt? Find(Guid reference) => FindEntry(reference)?.Attempt;

    public string Status(Guid reference) => FindEntry(reference) is { } entry
        ? Volatile.Read(ref entry.Confirmation) switch { 1 => "Succeeded", 2 => "Failed", _ => "Pending" }
        : "Pending";

    public bool TryConfirm(Guid reference, bool succeeded) => FindEntry(reference) is { } entry &&
        Interlocked.CompareExchange(ref entry.Confirmation, succeeded ? 1 : 2, 0) == 0;

    private Entry? FindEntry(Guid reference) => cache.Get<Entry>(reference);

    public void Dispose() => cache.Dispose();

    private sealed class Entry(VnpaySandboxAttempt attempt)
    {
        public VnpaySandboxAttempt Attempt { get; } = attempt;
        public int Confirmation;
    }
}
