using Dental.Api.Extensions;
using Dental.Application.Common;
using Dental.Application.Features.MOD_FDI.DTOs;
using Dental.Application.Features.MOD_FDI.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/visits/{visitId:int}/tooth-conditions")]
[Authorize]
public sealed class ToothConditionsController(ToothConditionService service, ICurrentUser user) : ControllerBase
{
    [HttpGet("~/api/patients/{patientId:int}/teeth/latest-conditions")]
    [Authorize(Policy = AppPolicies.PatientView)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> GetLatestForPatient(int patientId, CancellationToken ct)
    {
        if (user.UserId is not int userId) return Unauthorized();
        Response.Headers.CacheControl = "no-store";
        var result = await service.GetLatestForPatientAsync(patientId, userId, user.RoleCode, ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpGet]
    [Authorize(Policy = AppPolicies.PatientView)]
    public async Task<IActionResult> Get(int visitId, CancellationToken ct)
    {
        if (user.UserId is not int userId) return Unauthorized();
        var result = await service.GetAsync(visitId, userId, user.RoleCode, ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost]
    [Authorize(Policy = AppPolicies.FdiConditionWrite)]
    public async Task<IActionResult> Add(int visitId, ToothConditionRequest request, CancellationToken ct)
    {
        if (user.UserId is not int userId) return Unauthorized();
        var result = await service.AddAsync(visitId, request, userId, user.RoleCode,
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : StatusCode(201, result.Value);
    }

    [HttpPut("{conditionId:int}")]
    [Authorize(Policy = AppPolicies.FdiConditionWrite)]
    public async Task<IActionResult> Update(int visitId, int conditionId, ToothConditionRequest request, CancellationToken ct)
    {
        if (user.UserId is not int userId) return Unauthorized();
        var result = await service.UpdateAsync(visitId, conditionId, request, userId, user.RoleCode,
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpDelete("{conditionId:int}")]
    [Authorize(Policy = AppPolicies.FdiConditionWrite)]
    public async Task<IActionResult> Delete(int visitId, int conditionId, CancellationToken ct)
    {
        if (user.UserId is not int userId) return Unauthorized();
        var result = await service.DeleteAsync(visitId, conditionId, userId, user.RoleCode,
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : NoContent();
    }

    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => StatusCodes.Status404NotFound,
        "GEN_002" => StatusCodes.Status403Forbidden,
        "FDI_003" or "FDI_006" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest,
    });
}
