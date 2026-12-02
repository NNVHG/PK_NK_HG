using Dental.Domain.Enums;

namespace Dental.Application.Features.Queue.DTOs;

public sealed record CheckInRequest(
    int PatientId,
    int? AppointmentId = null,
    int? DentistId = null,
    string? Notes = null,
    string? CitizenId = null,
    string? Phone = null,
    IdentityDocumentType? DocumentType = null,
    string? NationalityCode = null,
    string? GuardianFullName = null,
    string? GuardianRelationship = null,
    bool GuardianVerifiedAtCounter = false,
    string? FullName = null,
    DateOnly? DateOfBirth = null,
    string? Gender = null,
    string? Email = null,
    string? Address = null
);
