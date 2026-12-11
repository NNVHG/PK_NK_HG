using Dental.Api.Extensions;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/vnpay/installment")]
[Authorize(Policy = AppPolicies.CashPaymentWrite)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VnpayInstallmentController(VnpayInstallmentService service, ICurrentUser user) : ControllerBase
{
    [HttpGet("availability")]
    public IActionResult Availability() => user.UserId is null ? Unauthorized() : Ok(new { enabled = service.IsEnabled });

    [HttpPost("confirm/{invoiceId:int}"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Confirm(int invoiceId, VnpayInstallmentConfirmation request, CancellationToken ct)
    {
        if (user.UserId is not int actor) return Unauthorized();
        var result = await service.ConfirmAsync(invoiceId, actor, user.RoleCode, request,
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsSuccess ? Ok(result.Value) : result.Error.ToActionResult(result.Error.Code switch
        {
            "GEN_001" => StatusCodes.Status404NotFound,
            "GEN_002" => StatusCodes.Status403Forbidden,
            "GEN_003" or "BIL_032" => StatusCodes.Status400BadRequest,
            _ => StatusCodes.Status409Conflict,
        });
    }
}
