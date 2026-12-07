using System.Text.Json.Serialization;
using Dental.Application.Common;
using Dental.Application.Features.Patients.DTOs;
using Dental.Application.Features.Patients.Errors;
using Microsoft.AspNetCore.Mvc;

namespace Dental.Api.Extensions;

public sealed record ApiErrorResponse(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message);

public sealed record ApiDetailedErrorResponse(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("details")] object Details);

public sealed record DuplicatePatientErrorResponse(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("duplicates")] IReadOnlyList<PatientDuplicateInfo> Duplicates);

public static class ErrorResultExtensions
{
    public static ObjectResult ToActionResult(
        this Error error,
        int statusCode,
        bool includeDetails = false)
    {
        ArgumentNullException.ThrowIfNull(error);

        object payload = includeDetails && error.Details is not null
            ? new ApiDetailedErrorResponse(error.Code, error.Message, error.Details)
            : new ApiErrorResponse(error.Code, error.Message);

        return new ObjectResult(payload) { StatusCode = statusCode };
    }

    public static ConflictObjectResult ToConflictObjectResult(this PatientPossibleDuplicateError duplicateError)
    {
        ArgumentNullException.ThrowIfNull(duplicateError);

        var payload = new DuplicatePatientErrorResponse(
            duplicateError.Code,
            duplicateError.Message,
            duplicateError.Duplicates);

        return new ConflictObjectResult(payload);
    }
}
