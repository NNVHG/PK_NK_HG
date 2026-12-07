using Dental.Api.Extensions;
using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;
namespace Dental.Api.Controllers;
[ApiController]
[Route("api/invoices/{invoiceId:int}/payments/{paymentId:int}")]
[Authorize(Policy = AppPolicies.CashPaymentWrite)]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class PaymentReceiptsController(ReceiptPrintService service, ICurrentUser user) : ControllerBase
{
    [HttpGet("receipt")]
    public Task<IActionResult> Preview(int invoiceId, int paymentId, CancellationToken ct) => Get(invoiceId, paymentId, false, ct);
    [HttpPost("reprint")]
    public Task<IActionResult> Print(int invoiceId, int paymentId, CancellationToken ct) => Get(invoiceId, paymentId, true, ct);
    private async Task<IActionResult> Get(int invoiceId, int paymentId, bool print, CancellationToken ct)
    {
        if (user.UserId is not int actor) return Unauthorized();
        var result = await service.GetAsync(new(invoiceId, paymentId), actor, user.RoleCode, print, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }

    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => StatusCodes.Status404NotFound,
        "GEN_002" => StatusCodes.Status403Forbidden,
        "GEN_003" => StatusCodes.Status400BadRequest,
        _ => StatusCodes.Status409Conflict,
    });
}
