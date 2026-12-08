using System.Text.Json.Serialization;
using Dental.Application.Common;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;

namespace Dental.Api.Extensions;

public sealed record ValidationFieldErrorResponse(
    [property: JsonPropertyName("field")] string Field,
    [property: JsonPropertyName("message")] string Message);

public sealed record ValidationErrorResponse(
    [property: JsonPropertyName("code")] string Code,
    [property: JsonPropertyName("message")] string Message,
    [property: JsonPropertyName("errors")] IReadOnlyList<ValidationFieldErrorResponse> Errors);

public static class ValidationResultExtensions
{
    public static BadRequestObjectResult ToBadRequestObjectResult(
        this ValidationResult validation,
        string? code = null,
        string? message = null)
    {
        ArgumentNullException.ThrowIfNull(validation);

        var payload = new ValidationErrorResponse(
            code ?? Error.Validation.Code,
            message ?? Error.Validation.Message,
            validation.Errors
                .Select(error => new ValidationFieldErrorResponse(error.PropertyName, error.ErrorMessage))
                .ToArray());

        return new BadRequestObjectResult(payload);
    }
}
