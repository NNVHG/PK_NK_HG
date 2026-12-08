using AppPolicies = Dental.Api.Policies.Policies;
using Dental.Api.Extensions;
using Dental.Application.Common;
using Dental.Application.Features.MOD_MST.DTOs;
using Dental.Application.Features.MOD_MST.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/master/chairs")]
[Authorize]
public sealed class DentalChairsController(DentalChairService service, ICurrentUser actor) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AppPolicies.DentalChairView)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> GetPage([FromQuery] DentalChairQuery request, CancellationToken ct)
    {
        var result = await service.GetPageAsync(actor.RoleCode, request, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }
    [HttpPost]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Create([FromBody] CreateDentalChairRequest request, CancellationToken ct)
    {
        if (actor.UserId is not int actorId) return Unauthorized();
        var result = await service.CreateAsync(actorId, actor.RoleCode, request, ct);
        return result.IsSuccess ? StatusCode(201, result.Value) : Failure(result.Error);
    }
    [HttpPut("{id:int}")]
    [Authorize(Policy = AppPolicies.AdminOnly)]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateDentalChairRequest request, CancellationToken ct)
    {
        if (actor.UserId is not int actorId) return Unauthorized();
        var result = await service.UpdateAsync(id, actorId, actor.RoleCode, request, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }
    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => StatusCodes.Status404NotFound,
        "GEN_002" => StatusCodes.Status403Forbidden,
        "MST_051" or "MST_052" or "MST_053" or "MST_054" or "MST_055" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest
    });
}
