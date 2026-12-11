using Dental.Api.Extensions;
using Dental.Api.Features.MOD_BIL;
using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/vnpay/installment/sandbox")]
[Authorize(Policy = AppPolicies.CashPaymentWrite)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class VnpayInstallmentSandboxController(
    VnpayInstallmentSandboxService service, ICurrentUser user, IWebHostEnvironment environment) : ControllerBase
{
    private bool Available => environment.IsDevelopment() && service.IsConfigured;

    [HttpGet("availability")]
    public IActionResult Availability() => user.UserId is null ? Unauthorized() : Ok(new { enabled = Available });

    [HttpGet("plans/{invoiceId:int}")]
    public async Task<IActionResult> Plans(int invoiceId, CancellationToken ct)
    {
        if (!Available) return NotFound();
        if (user.UserId is null) return Unauthorized();
        var result = await service.QuoteAsync(invoiceId, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }

    [HttpPost("checkout/{invoiceId:int}"), RequestSizeLimit(8192)]
    public async Task<IActionResult> Checkout(int invoiceId, VnpayInstallmentSelection selection, CancellationToken ct)
    {
        if (!Available) return NotFound();
        if (user.UserId is not int actor) return Unauthorized();
        var result = await service.StartAsync(invoiceId, actor, selection, HttpContext.Connection.RemoteIpAddress,
            Request.Headers.UserAgent.ToString(), ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }

    [HttpGet("return")]
    public IActionResult ReadReturn()
    {
        if (!Available) return NotFound();
        if (user.UserId is not int actor) return Unauthorized();
        if (!VnpayCallbackQuery.TryRead(Request, out var fields)) return BadRequest();
        var result = service.ReadReturn(fields, actor);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }

    [AllowAnonymous, HttpGet("ipn")]
    public IActionResult Ipn()
    {
        if (!Available) return NotFound();
        var result = VnpayCallbackQuery.TryRead(Request, out var fields) ? service.ReceiveIpn(fields) : new("97", "Invalid signature");
        return new JsonResult(result, new System.Text.Json.JsonSerializerOptions());
    }

    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => 404,
        "GEN_003" => 400,
        "BIL_ISP_GATEWAY" => 502,
        _ => 409,
    });
}
