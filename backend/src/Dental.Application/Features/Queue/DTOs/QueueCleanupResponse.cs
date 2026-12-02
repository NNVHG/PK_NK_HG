namespace Dental.Application.Features.Queue.DTOs;

public sealed record QueueCleanupResponse(int CancelledCount, int RolledOverCount, DateOnly LastExpiredDate,
    int AutoRejectedRequestCount = 0, int AutoScheduledRequestCount = 0);
