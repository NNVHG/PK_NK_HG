using System.Text.Json.Serialization;

namespace Dental.Application.Features.Patients.DTOs;

public sealed record PatientResponse(
    int PatientId,
    string PatientCode,
    string FullName,
    DateOnly DateOfBirth,
    string? Gender,
    string Phone,
    string? Email,
    string? Address,
    bool IsActive,
    bool HasUserAccount = false,
    bool HasActiveGuardian = false,
    bool IsUnderFourteen = false,
    bool MissingGuardianAccount = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? CitizenIdMasked = null);
