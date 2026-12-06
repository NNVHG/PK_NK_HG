using System.Text.Json;
using Dental.Api.Features.MOD_BIL;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/vnpay/payment")]
[Authorize(Policy = AppPolicies.CashPaymentWrite)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VnpayPaymentController(
    VnpayPaymentService service, ICurrentUser user, IWebHostEnvironment environment) : ControllerBase
{
    private bool Available => environment.IsProduction() && service.IsConfigured;

    [HttpGet("availability")]
    public IActionResult Availability() => user.UserId is null ? Unauthorized() : Ok(new { enabled = Available });

    [HttpPost("checkout/{invoiceId:int}")]
    public async Task<IActionResult> Start(int invoiceId, CancellationToken ct)
    {
        if (!Available) return NotFound();
        if (user.UserId is not int actor || user.RoleCode is not { } role) return Unauthorized();
        var result = await service.StartAsync(invoiceId, actor, role, HttpContext.Connection.RemoteIpAddress, ct);
        return result.IsSuccess ? Ok(result.Value) : StatusCode(result.Error.Code switch
        {
            "GEN_001" => 404,
            "GEN_002" => 403,
            "GEN_003" => 400,
            _ => 409
        }, new { code = result.Error.Code, message = result.Error.Message });
    }

    [HttpGet("return")]
    public async Task<IActionResult> ReadReturn(CancellationToken ct)
    {
        if (!Available) return NotFound();
        if (user.UserId is not int actor) return Unauthorized();
        if (!VnpayCallbackQuery.TryRead(Request, out var fields)) return BadRequest();
        var result = await service.ReadReturnAsync(fields, actor, ct);
        return result.IsSuccess ? Ok(result.Value)
            : StatusCode(result.Error.Code == "GEN_001" ? 404 : 400, new { message = result.Error.Message });
    }

    [AllowAnonymous]
    [HttpGet("ipn")]
    public async Task<IActionResult> Ipn(CancellationToken ct)
    {
        if (!Available) return NotFound();
        var acknowledgement = VnpayCallbackQuery.TryRead(Request, out var fields)
            ? await service.ReceiveAsync(fields, ct)
            : new("97", "Invalid signature");
        return new JsonResult(acknowledgement, new JsonSerializerOptions());
    }
}
