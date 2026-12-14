using Dental.Api.Extensions;
using Dental.Api.RateLimiting;
using Dental.Application.Common;
using Dental.Application.Features.MOD_RX;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
namespace Dental.Api.Controllers;
[ApiController]
[Route("api/public/prescriptions/{code}")]
[AllowAnonymous]
[EnableRateLimiting(PublicPrescriptionRateLimits.Policy)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PublicPrescriptionsController(PublicPrescriptionService service) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Summary(string code, CancellationToken ct)
    {
        var r = await service.SummaryAsync(code, ct);
        return r.IsSuccess ? Ok(r.Value) : Failure(r.Error);
    }
    [HttpPost("verify")]
    [EnableRateLimiting(PublicPrescriptionRateLimits.VerifyPolicy)]
    public async Task<IActionResult> Verify(string code, PublicPrescriptionVerifyRequest request, CancellationToken ct)
    {
        var r = await service.VerifyAsync(code, request, PublicPrescriptionRateLimits.ResolveClientIp(HttpContext), ct);
        return r.IsSuccess ? Ok(r.Value) : Failure(r.Error);
    }
    [HttpGet("details")]
    public async Task<IActionResult> Details(string code, CancellationToken ct)
    {
        var r = await service.DetailsAsync(code, Request.Headers["X-Prescription-View-Token"].ToString(), ct);
        return r.IsSuccess ? Ok(r.Value) : Failure(r.Error);
    }
    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => StatusCodes.Status404NotFound,
        "GEN_002" => StatusCodes.Status403Forbidden,
        "RX_PUBLIC_LOCKED" => StatusCodes.Status429TooManyRequests,
        _ => StatusCodes.Status400BadRequest,
    });
}
