using AppPolicies = Dental.Api.Policies.Policies;
using Dental.Api.Extensions;
using Dental.Api.RateLimiting;
using Dental.Application.Common;
using Dental.Application.Features.MOD_AUTH;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/auth/patient-phone-change")]
[Authorize(Policy = AppPolicies.PatientPhoneChange)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[RequestSizeLimit(8192)]
public sealed class PatientPhoneChangeController(PatientPhoneChangeService service, ICurrentUser current) : ControllerBase
{
    [HttpPost("preview")]
    [EnableRateLimiting(PatientPhoneChangeRateLimits.Read)]
    public async Task<IActionResult> Preview(PatientPhonePreviewRequest request, CancellationToken ct)
    {
        if (current.UserId is not int userId) return Unauthorized();
        var result = await service.PreviewAsync(userId, request, ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }
    [HttpPost("change")]
    [EnableRateLimiting(PatientPhoneChangeRateLimits.Confirm)]
    public async Task<IActionResult> Change(PatientPhoneChangeCommand request, CancellationToken ct)
    {
        if (current.UserId is not int userId) return Unauthorized();
        var result = await service.ChangeAsync(userId, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }
    // Client cũ phải tải lại trang; luồng OTP trước khi lưu không được bỏ qua bước xác nhận mật khẩu hiện tại.
    [HttpPost("request")]
    [HttpPost("confirm")]
    [EnableRateLimiting(PatientPhoneChangeRateLimits.Confirm)]
    public IActionResult Retired() => StatusCode(410, new { code = "PAT_PHONE_FLOW_RETIRED", message = "Vui lòng tải lại trang để đổi SĐT bằng mật khẩu hiện tại." });
    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "PAT_PHONE_SMS_UNAVAILABLE" => StatusCodes.Status503ServiceUnavailable,
        "PAT_PHONE_RATE" => StatusCodes.Status429TooManyRequests,
        "PAT_PHONE_STALE" or "PAT_PHONE_NUMBER" => StatusCodes.Status409Conflict,
        var c when c == Error.Forbidden.Code => StatusCodes.Status403Forbidden,
        var c when c == Error.Conflict.Code => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest
    });
}
