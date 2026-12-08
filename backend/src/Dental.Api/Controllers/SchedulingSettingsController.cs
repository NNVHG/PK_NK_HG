using Dental.Api.Extensions;
using Dental.Application.Common;
using Dental.Application.Features.MOD_MST.Services;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ApiPolicies = Dental.Api.Policies.Policies;
namespace Dental.Api.Controllers;

[ApiController, Route("api/master/configs"), Authorize(Policy = ApiPolicies.AdminOnly)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class SchedulingSettingsController(SchedulingSettingsService service, ICurrentUser user) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Read(CancellationToken ct) => Map(await service.ReadAsync(user.UserId, user.RoleCode, ct));
    [HttpPut, RequestSizeLimit(8192)]
    public async Task<IActionResult> Save(SchedulingSettingsRequest request, CancellationToken ct) => Map(await service.SaveAsync(user.UserId, user.RoleCode, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct));
    private IActionResult Map<T>(Result<T> r) => r.IsSuccess ? Ok(r.Value) : Failure(r.Error);

    private static IActionResult Failure(Error error)
    {
        var responseError = error.Code == "GEN_004"
            ? new Error(error.Code, "Cấu hình đã thay đổi. Tải lại trước khi lưu.")
            : error;

        return responseError.ToActionResult(error.Code switch
        {
            "GEN_002" => StatusCodes.Status403Forbidden,
            "AUTH_003" => StatusCodes.Status401Unauthorized,
            "GEN_004" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        });
    }
}
