using Dental.Api.Extensions;
using Dental.Api.RateLimiting;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using AppPolicies = Dental.Api.Policies.Policies;

namespace Dental.Api.Features.MOD_PAT;

[ApiController]
[Authorize(Policy = AppPolicies.PatientSafetyAlertsView)]
[EnableRateLimiting(PreExamChangesRateLimits.Policy)]
[Route("api/patients/{patientId:int}/pre-exam/changes")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class PatientPreExamChangesController(PatientPreExamChanges changes, IPatientRepository patients) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Wait(int patientId, [FromQuery] Guid? after, CancellationToken ct)
    {
        if (patientId <= 0 || await patients.GetByIdAsync(patientId, ct) is null) return NotFound();

        var revision = await changes.TryWaitAsync(patientId, after, ct);
        if (revision is null)
        {
            Response.Headers.CacheControl = "no-store";
            return StatusCode(
                StatusCodes.Status429TooManyRequests,
                new ApiErrorResponse(RateLimitHelpers.DefaultRejectionCode, RateLimitHelpers.DefaultRejectionMessage));
        }

        return Ok(new { revision = revision.Value });
    }
}
