using AppPolicies = Dental.Api.Policies.Policies;
using Dental.Api.Extensions;
using Dental.Api.RateLimiting;
using Dental.Application.Common;
using Dental.Application.Features.Staff;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.Controllers;

[ApiController]
[Authorize(Policy = AppPolicies.StaffAny)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(8192)]
public sealed class StaffPhoneChangeController(StaffPhoneChangeService service, ICurrentUser current) : ControllerBase
{
    [HttpPost("api/staff/{id:int}/phone-change")]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    [EnableRateLimiting(StaffPhoneChangeRateLimits.Request)]
    public async Task<IActionResult> RequestChange(int id, StaffPhoneChangeRequest request, CancellationToken ct)
    {
        if (current.UserId is not int actor) return Unauthorized();
        var result = await service.RequestAsync(actor, id, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Accepted(result.Value);
    }
    [HttpGet("api/auth/staff-phone-change")]
    [EnableRateLimiting(StaffPhoneChangeRateLimits.Read)]
    public async Task<IActionResult> Pending(CancellationToken ct)
    {
        if (current.UserId is not int userId) return Unauthorized();
        var result = await service.PendingAsync(userId, ct);
        return result.IsFailure ? Failure(result.Error) : Ok(new { pending = result.Value });
    }
    [HttpPost("api/auth/staff-phone-change/confirm")]
    [EnableRateLimiting(StaffPhoneChangeRateLimits.Confirm)]
    public async Task<IActionResult> Confirm(StaffPhoneChangeConfirmation request, CancellationToken ct)
    {
        if (current.UserId is not int userId) return Unauthorized();
        var result = await service.ConfirmAsync(userId, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(new { completed = true });
    }
    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "STAFF_PHONE_SMS_UNAVAILABLE" => StatusCodes.Status503ServiceUnavailable,
        "STAFF_PHONE_OTP_RATE" => StatusCodes.Status429TooManyRequests,
        var c when c == Error.Forbidden.Code => StatusCodes.Status403Forbidden,
        var c when c == Error.NotFound.Code => StatusCodes.Status404NotFound,
        var c when c == Error.Conflict.Code || c == Error.StaffPhoneExists.Code => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest
    });
}
