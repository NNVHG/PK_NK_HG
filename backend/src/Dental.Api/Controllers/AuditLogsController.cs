using AppPolicies = Dental.Api.Policies.Policies;
using Dental.Api.Extensions;
using Dental.Application.Features.Auth.DTOs;
using Dental.Application.Features.Auth.Services;
using Dental.Application.Features.Auth.Validators;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/audit-logs")]
[Authorize(Policy = AppPolicies.AdminOnly)]
public sealed class AuditLogsController : ControllerBase
{
    private readonly AuditLogService _auditLogService;
    private readonly AuditLogQueryRequestValidator _validator;

    public AuditLogsController(AuditLogService auditLogService, AuditLogQueryRequestValidator validator)
    {
        _auditLogService = auditLogService;
        _validator = validator;
    }

    [HttpGet]
    public async Task<IActionResult> GetAuditLogs([FromQuery] AuditLogQueryRequest request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return validation.ToBadRequestObjectResult("VALIDATION_ERROR", "Dữ liệu lọc không hợp lệ.");

        var result = await _auditLogService.GetPageAsync(request, ct);
        return Ok(result);
    }
}
