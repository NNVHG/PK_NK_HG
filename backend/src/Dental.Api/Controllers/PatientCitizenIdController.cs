using Dental.Api.Extensions;
using Dental.Application.Common;
using Dental.Application.Features.MOD_PAT;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;
namespace Dental.Api.Controllers;

[ApiController]
[Route("api/patients/{patientId:int}/citizen-id")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PatientCitizenIdController(PatientCitizenIdService service, ICurrentUser actor) : ControllerBase
{
    [HttpGet]
    [Authorize(Policy = AppPolicies.PatientView)]
    public async Task<IActionResult> Read(int patientId, CancellationToken ct)
    {
        if (actor.UserId is not int id) return Unauthorized();
        var result = await service.ReadAsync(patientId, id, actor.RoleCode, ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }
    [HttpPut]
    [Authorize(Policy = AppPolicies.PatientManage)]
    public async Task<IActionResult> Save(int patientId, CitizenIdRequest request, CancellationToken ct)
    {
        if (actor.UserId is not int id) return Unauthorized();
        var result = await service.SaveAsync(patientId, id, actor.RoleCode, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsSuccess ? Ok(result.Value) : Failure(result.Error);
    }
    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => StatusCodes.Status404NotFound,
        "GEN_002" => StatusCodes.Status403Forbidden,
        "PAT_ID_DUPLICATE" or "PAT_ID_CONFLICT" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest
    });
}
