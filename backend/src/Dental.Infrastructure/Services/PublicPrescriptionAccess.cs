using System.Security.Cryptography;
using System.Text.Json;
using Dental.Application.Features.MOD_RX;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Caching.Memory;

namespace Dental.Infrastructure.Services;
public sealed class PublicPrescriptionAccess(IDataProtectionProvider provider, TimeProvider clock) : IPublicPrescriptionAccess, IDisposable
{
    public const int MaxCodeFailures = 5;
    public const int MaxIpFailures = 15;
    public static readonly TimeSpan LockDuration = TimeSpan.FromMinutes(15);

    private readonly IDataProtector protector = provider.CreateProtector("MOD_RX.PublicPrescription.View.v1");
    private readonly MemoryCache attempts = new(new MemoryCacheOptions { SizeLimit = 10000 });
    private readonly MemoryCache ipAttempts = new(new MemoryCacheOptions { SizeLimit = 10000 });
    private readonly object gate = new();
    private sealed record Attempt(int Failures, DateTimeOffset ExpiresAt);
    private sealed record Grant(string Code, int PrescriptionId, int CitizenIdVersion, DateTimeOffset ExpiresAt);

    private Attempt? Current(MemoryCache cache, string key) =>
        cache.TryGetValue<Attempt>(key, out var item) && item!.ExpiresAt > clock.GetUtcNow() ? item : null;

    public bool IsLocked(string code)
    {
        lock (gate) return Current(attempts, code) is { Failures: >= MaxCodeFailures };
    }

    public bool IsIpLocked(string ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress)) return false;
        var key = ipAddress.Trim();
        lock (gate) return Current(ipAttempts, key) is { Failures: >= MaxIpFailures };
    }

    public bool RecordResult(string code, bool success)
    {
        lock (gate)
        {
            var state = Current(attempts, code);
            if (state is { Failures: >= MaxCodeFailures }) return false;
            if (success) { attempts.Remove(code); return true; }
            var next = new Attempt((state?.Failures ?? 0) + 1, clock.GetUtcNow().Add(LockDuration));
            // Clock check above supports deterministic tests; cache TTL also bounds memory in production.
            attempts.Set(code, next, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = LockDuration });
            return attempts.TryGetValue<Attempt>(code, out _) && next.Failures < MaxCodeFailures;
        }
    }

    public bool RecordIpFailure(string ipAddress)
    {
        if (string.IsNullOrWhiteSpace(ipAddress)) return true;
        var key = ipAddress.Trim();
        lock (gate)
        {
            var state = Current(ipAttempts, key);
            if (state is { Failures: >= MaxIpFailures }) return false;
            var next = new Attempt((state?.Failures ?? 0) + 1, clock.GetUtcNow().Add(LockDuration));
            // Separate cache bounds cross-code IP tracking without allowing unknown codes to evict per-code locks.
            ipAttempts.Set(key, next, new MemoryCacheEntryOptions { Size = 1, AbsoluteExpirationRelativeToNow = LockDuration });
            return ipAttempts.TryGetValue<Attempt>(key, out _) && next.Failures < MaxIpFailures;
        }
    }

    public PublicPrescriptionSession Issue(string code, int prescriptionId, int citizenIdVersion)
    {
        var expiry = clock.GetUtcNow().Add(LockDuration);
        return new(protector.Protect(JsonSerializer.Serialize(new Grant(code, prescriptionId, citizenIdVersion, expiry))), expiry);
    }

    public bool Validate(string code, int prescriptionId, int citizenIdVersion, string token)
    {
        try
        {
            var grant = JsonSerializer.Deserialize<Grant>(protector.Unprotect(token));
            return grant is not null && grant.Code == code && grant.PrescriptionId == prescriptionId &&
                grant.CitizenIdVersion == citizenIdVersion && grant.ExpiresAt > clock.GetUtcNow();
        }
        catch (Exception error) when (error is CryptographicException or JsonException or FormatException or ArgumentException) { return false; }
    }

    public void Dispose()
    {
        attempts.Dispose();
        ipAttempts.Dispose();
    }
}
