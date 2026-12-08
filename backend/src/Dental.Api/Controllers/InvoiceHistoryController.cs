using Dental.Api.Extensions;
using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.DTOs;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;
namespace Dental.Api.Controllers;
[ApiController]
[Route("api/invoices")]
[Authorize(Policy = AppPolicies.CashPaymentWrite)]
public sealed class InvoiceHistoryController(InvoiceHistoryService service, ICurrentUser user) : ControllerBase
{
    [HttpGet]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Get([FromQuery] InvoiceHistoryQuery request, CancellationToken ct)
    {
        if (user.UserId is null) return Unauthorized();
        var result = await service.GetAsync(request, user.RoleCode, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }

    private static IActionResult Failure(Error error) => error.ToActionResult(
        error.Code == "GEN_002" ? StatusCodes.Status403Forbidden : StatusCodes.Status400BadRequest);
}
