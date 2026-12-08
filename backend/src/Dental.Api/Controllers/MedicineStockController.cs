using Dental.Api.Extensions;
using Dental.Api.Filters;
using Dental.Application.Common;
using Dental.Application.Features.MOD_RX;
using Dental.Application.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using AppPolicies = Dental.Api.Policies.Policies;

namespace Dental.Api.Controllers;

[ApiController, Authorize, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MedicineStockController(MedicineStockService service, ICurrentUser actor) : ControllerBase
{
    [HttpGet("api/medicine-stock/{id:int}"), Authorize(Policy = AppPolicies.MedicineStockView)]
    public async Task<IActionResult> Read(int id, [FromQuery] int beforeId = 0, CancellationToken ct = default)
    {
        if (actor.UserId is not int userId) return Unauthorized();
        return Respond(await service.ReadAsync(id, beforeId, userId, actor.RoleCode, ct));
    }
    [HttpPost("api/medicine-stock/{id:int}/receipts"), Authorize(Policy = AppPolicies.MedicineStockReceiptWrite), RequestSizeLimit(8192), MedicineStockBodyLimit]
    public async Task<IActionResult> Receive(int id, MedicineStockReceiptRequest request, CancellationToken ct)
    {
        if (actor.UserId is not int userId) return Unauthorized();
        var result = await service.ReceiveAsync(id, request, userId, actor.RoleCode, ct);
        return result.IsSuccess ? StatusCode(result.Value!.Replayed ? 200 : 201, result.Value) : Respond(result);
    }
    [HttpGet("api/visits/{visitId:int}/prescription/stock"), Authorize(Policy = AppPolicies.PrescriptionWrite)]
    public async Task<IActionResult> Availability(int visitId, [FromQuery] int[] medicineIds, CancellationToken ct)
    {
        if (actor.UserId is not int userId) return Unauthorized();
        return Respond(await service.AvailabilityAsync(visitId, medicineIds, userId, actor.RoleCode, ct));
    }
    private IActionResult Respond<T>(Result<T> result) => result.IsSuccess ? Ok(result.Value) : Failure(result.Error);

    private static IActionResult Failure(Error error) => error.ToActionResult(error.Code switch
    {
        "GEN_001" => StatusCodes.Status404NotFound,
        "GEN_002" => StatusCodes.Status403Forbidden,
        "RX_LOCKED" or "MED_STOCK_CONFLICT" or "MED_STOCK_STALE" or "MED_STOCK_LIMIT" => StatusCodes.Status409Conflict,
        _ => StatusCodes.Status400BadRequest
    });
}

public sealed class MedicineStockBodyLimitAttribute() : JsonBodyLimitAttribute(
    8192,
    "MED_STOCK_BODY_LIMIT",
    "Phiếu nhập thuốc vượt dung lượng cho phép.");
