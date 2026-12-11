using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;

namespace Dental.Api.Features.MOD_PAT;

[ApiController]
[Authorize(Policy = AppPolicies.PatientSafetyAlertsView)]
[Route("api/patients/{patientId:int}/pre-exam/changes")]
[ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class PatientPreExamChangesController(PatientPreExamChanges changes, IPatientRepository patients) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Wait(int patientId, [FromQuery] Guid? after, CancellationToken ct)
    {
        if (patientId <= 0 || await patients.GetByIdAsync(patientId, ct) is null) return NotFound();
        var revision = await changes.WaitAsync(patientId, after, ct);
        return Ok(new { revision });
    }
}
