using Dental.Api.Extensions;
using Dental.Application.Common;
using Dental.Application.Features.MOD_BIL.DTOs;
using Dental.Application.Features.MOD_BIL.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;
using System.Text.RegularExpressions;
namespace Dental.Api.Controllers;
[ApiController]
[Route("api/invoices/lookup")]
[Authorize(Policy = AppPolicies.CashPaymentWrite)]
public sealed class InvoiceLookupController(InvoiceLookupService service, ICurrentUser user) : ControllerBase
{
    [HttpGet("dispensing")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> ListForDispensing([FromServices] IInvoiceLookupRepository repository,
        [FromQuery] bool partial, [FromQuery] DateOnly? invoiceDate, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        if (user.UserId is null) return Unauthorized();
        if (page is < 1 or > 1000000 || invoiceDate == DateOnly.MinValue || invoiceDate == DateOnly.MaxValue)
            return BadRequest();

        return Ok(await repository.ListForDispensingAsync(partial, page, invoiceDate, ct));
    }

    [HttpGet("prescription")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> ByPrescription([FromServices] IInvoiceLookupRepository repository,
        [FromQuery] string code, CancellationToken ct)
    {
        if (user.UserId is null) return Unauthorized();
        if (code is null || code.Length > 30 || !Regex.IsMatch(code, @"\ARX-[0-9]{8}-[0-9]{4,}\z")) return BadRequest();
        var invoice = await repository.FindByPrescriptionCodeAsync(code, ct);
        return invoice is null ? NotFound() : Ok(invoice);
    }
    [HttpGet]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Get([FromQuery] InvoiceLookupRequest request, CancellationToken ct)
    {
        if (user.UserId is null) return Unauthorized();
        var result = await service.GetAsync(request, user.RoleCode, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }

    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => StatusCodes.Status404NotFound,
        "GEN_002" => StatusCodes.Status403Forbidden,
        _ => StatusCodes.Status400BadRequest,
    });
}
