using System.Globalization;
using AppPolicies = Dental.Api.Policies.Policies;
using Dental.Api.Extensions;
using Dental.Api.RateLimiting;
using Dental.Application.Common;
using Dental.Application.Features.MOD_CHK;
using Dental.Application.Features.Queue.DTOs;
using Dental.Application.Features.Queue.Services;
using Dental.Application.Features.Queue.Validators;
using Dental.Application.Interfaces;
using Dental.Domain.Constants;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Dental.Api.Controllers;

[ApiController]
[Route("api/queue")]
[Authorize]
public sealed class QueueController : ControllerBase
{
    private readonly QueueService _queueService;
    private readonly ICurrentUser _currentUser;
    private readonly CheckInRequestValidator _checkInValidator;
    private readonly CheckInDebtRequestValidator _checkInDebtValidator;
    private readonly QueueQueryRequestValidator _queryValidator;
    private readonly UpdateQueueStatusRequestValidator _statusValidator;
    private readonly CallNextRequestValidator _callNextValidator;
    private readonly CancelWaitingRequestValidator _cancelWaitingValidator;

    public QueueController(
        QueueService queueService,
        ICurrentUser currentUser,
        CheckInRequestValidator checkInValidator,
        CheckInDebtRequestValidator checkInDebtValidator,
        QueueQueryRequestValidator queryValidator,
        UpdateQueueStatusRequestValidator statusValidator,
        CallNextRequestValidator callNextValidator,
        CancelWaitingRequestValidator cancelWaitingValidator)
    {
        _queueService = queueService;
        _currentUser = currentUser;
        _checkInValidator = checkInValidator;
        _checkInDebtValidator = checkInDebtValidator;
        _queryValidator = queryValidator;
        _statusValidator = statusValidator;
        _callNextValidator = callNextValidator;
        _cancelWaitingValidator = cancelWaitingValidator;
    }

    [HttpGet("my-unfinished-visits")]
    [Authorize(Roles = RoleCodes.Dentist, Policy = AppPolicies.QueueView)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MyUnfinishedVisits(CancellationToken ct)
        => _currentUser.UserId is int dentistId && _currentUser.RoleCode == RoleCodes.Dentist
            ? Ok(await _queueService.GetUnfinishedVisitsAsync(dentistId, ct)) : Forbid();

    [HttpGet("overnight-in-progress")]
    [Authorize(Roles = RoleCodes.Dentist, Policy = AppPolicies.QueueView)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Overnight(CancellationToken ct)
        => _currentUser.UserId is int dentistId
            ? Ok(await _queueService.GetOvernightVisitsAsync(dentistId, ct)) : Unauthorized();

    [HttpPost("{id:int}/overnight-continue")]
    [Authorize(Roles = RoleCodes.Dentist, Policy = AppPolicies.QueueStatusUpdate)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> ContinueOvernight(int id, CancellationToken ct)
        => ResolveOvernight(id, false, ct);

    [HttpPost("{id:int}/overnight-cancel")]
    [Authorize(Roles = RoleCodes.Dentist, Policy = AppPolicies.QueueStatusUpdate)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public Task<IActionResult> CancelOvernight(int id, CancellationToken ct)
        => ResolveOvernight(id, true, ct);

    private async Task<IActionResult> ResolveOvernight(int id, bool cancel, CancellationToken ct)
    {
        if (_currentUser.UserId is not int dentistId) return Unauthorized();
        var result = await _queueService.ResolveOvernightAsync(id, dentistId, cancel,
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost("check-in")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [Authorize(Policy = AppPolicies.QueueCheckIn)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CheckIn([FromBody] CheckInRequest request, CancellationToken ct)
    {
        var validation = await _checkInValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return validation.ToBadRequestObjectResult();

        if (_currentUser.UserId is not int actorUserId)
            return Unauthorized(new { code = Error.Unauthorized.Code, message = Error.Unauthorized.Message });

        var result = await _queueService.CheckInAsync(
            actorUserId,
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            ct);

        if (result.IsFailure)
            return Failure(result.Error);

        return StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpGet("check-in/{patientId:int}/outstanding-debt")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [Authorize(Policy = AppPolicies.QueueCheckIn)]
    [ProducesResponseType(typeof(OutstandingDebtResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetOutstandingDebt(int patientId, CancellationToken ct)
    {
        var request = new CheckInDebtRequest(patientId);
        var validation = await _checkInDebtValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return validation.ToBadRequestObjectResult();

        var result = await _queueService.GetOutstandingDebtAsync(patientId, ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpGet("check-in/open-entries")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [Authorize(Policy = AppPolicies.QueueCheckIn)]
    [ProducesResponseType(typeof(OpenCheckInEntry[]), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetOpenCheckInEntries([FromQuery] int[] patientIds, CancellationToken ct)
    {
        var result = await _queueService.GetOpenCheckInEntriesAsync(patientIds, ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpGet]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [Authorize(Policy = AppPolicies.QueueView)]
    [ProducesResponseType(typeof(PagedResult<QueueEntryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> GetQueue([FromQuery] QueueQueryRequest request, CancellationToken ct)
    {
        var validation = await _queryValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return validation.ToBadRequestObjectResult();

        var result = await _queueService.GetTodayQueueAsync(request, ct);
        return Ok(result.Value);
    }

    [HttpGet("{id:int}")]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [Authorize(Policy = AppPolicies.QueueView)]
    [ProducesResponseType(typeof(QueueEntryDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetQueueDetail(int id, CancellationToken ct)
    {
        var result = await _queueService.GetQueueEntryDetailAsync(id, ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost("{id:int}/cancel-waiting")]
    [Authorize(Policy = AppPolicies.QueueCheckIn)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CancelWaiting(int id, [FromBody] CancelWaitingRequest request, CancellationToken ct)
    {
        if (id <= 0) return Failure(Error.Validation);
        var validation = await _cancelWaitingValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return validation.ToBadRequestObjectResult();
        if (_currentUser.UserId is not int actorUserId) return Unauthorized();
        var result = await _queueService.CancelWaitingAsync(id, actorUserId, _currentUser.RoleCode ?? string.Empty,
            request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPut("{id:int}/status")]
    [Authorize(Policy = AppPolicies.QueueStatusUpdate)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateQueueStatusRequest request, CancellationToken ct)
    {
        var validation = await _statusValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return validation.ToBadRequestObjectResult();

        if (_currentUser.UserId is not int actorUserId)
            return Unauthorized(new { code = Error.Unauthorized.Code, message = Error.Unauthorized.Message });

        var actorRole = _currentUser.RoleCode ?? string.Empty;

        var result = await _queueService.UpdateQueueStatusAsync(
            id,
            actorUserId,
            actorRole,
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            ct);

        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost("{id:int}/skip")]
    [Authorize(Policy = AppPolicies.QueueSkip)]
    public Task<IActionResult> MarkAbsent(int id, [FromBody] QueueAbsenceRequest request,
        [FromServices] QueueAbsenceRequestValidator validator, CancellationToken ct)
        => ChangeAbsence(id, request, validator, false, ct);

    [HttpPost("{id:int}/recall")]
    [Authorize(Policy = AppPolicies.QueueCheckIn)]
    public Task<IActionResult> Recall(int id, [FromBody] QueueAbsenceRequest request,
        [FromServices] QueueAbsenceRequestValidator validator, CancellationToken ct)
        => ChangeAbsence(id, request, validator, true, ct);

    [HttpPost("{id:int}/return-to-waiting")]
    [Authorize(Policy = AppPolicies.QueueSkip)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> ReturnToWaiting(int id, [FromBody] QueueAbsenceRequest request,
        [FromServices] QueueAbsenceRequestValidator validator, CancellationToken ct)
    {
        if (id <= 0) return Failure(Error.Validation);
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return validation.ToBadRequestObjectResult();
        if (_currentUser.UserId is not int actorId) return Unauthorized();
        var result = await _queueService.ReturnToWaitingAsync(id, actorId, _currentUser.RoleCode ?? string.Empty,
            request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    private async Task<IActionResult> ChangeAbsence(int id, QueueAbsenceRequest request,
        QueueAbsenceRequestValidator validator, bool recall, CancellationToken ct)
    {
        if (id <= 0) return Failure(Error.Validation);
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return validation.ToBadRequestObjectResult();
        if (_currentUser.UserId is not int actorId) return Unauthorized();
        var result = await _queueService.ChangeAbsenceAsync(id, actorId, _currentUser.RoleCode ?? string.Empty,
            recall, request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost("call-next")]
    [Authorize(Policy = AppPolicies.QueueCall)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CallNext([FromBody] CallNextRequest? request, CancellationToken ct)
    {
        request ??= new CallNextRequest(null);
        var validation = await _callNextValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return validation.ToBadRequestObjectResult();

        if (_currentUser.UserId is not int actorUserId)
            return Unauthorized(new { code = Error.Unauthorized.Code, message = Error.Unauthorized.Message });

        var actorRole = _currentUser.RoleCode ?? string.Empty;

        var result = await _queueService.CallNextAsync(
            actorUserId,
            actorRole,
            request,
            HttpContext.Connection.RemoteIpAddress?.ToString(),
            ct);

        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost("{id:int}/call-on-tv")]
    [Authorize(Policy = AppPolicies.QueueTvCall)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CallOnTv(int id, CancellationToken ct)
    {
        if (id <= 0) return Failure(Error.Validation);
        if (_currentUser.UserId is not int actorId) return Unauthorized();

        var result = await _queueService.CallOnTvAsync(
            id, actorId, _currentUser.RoleCode ?? string.Empty, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpGet("call-dentists")]
    [Authorize(Policy = AppPolicies.QueueView)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> GetCallingDentists(CancellationToken ct)
    {
        var result = await _queueService.GetCallingDentistsAsync(_currentUser.RoleCode, ct);
        return result.IsSuccess ? Ok(result.Value) : Forbid();
    }

    [HttpPost("{id:int}/transfer")]
    [Authorize(Policy = AppPolicies.QueueTransfer)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> TransferDentist(int id, [FromBody] TransferDentistRequest request,
        [FromServices] TransferDentistRequestValidator validator, CancellationToken ct)
    {
        if (id <= 0) return Failure(Error.Validation);
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return validation.ToBadRequestObjectResult();
        if (_currentUser.UserId is not int actorId) return Unauthorized();

        var result = await _queueService.TransferDentistAsync(id, actorId, _currentUser.RoleCode ?? string.Empty,
            request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost("{id:int}/pause")]
    [Authorize(Policy = AppPolicies.QueueStatusUpdate)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> PauseVisit(int id, [FromBody] PauseVisitRequest request,
        [FromServices] PauseVisitRequestValidator validator, CancellationToken ct)
    {
        if (id <= 0) return Failure(Error.Validation);
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return validation.ToBadRequestObjectResult();
        if (_currentUser.UserId is not int actorId) return Unauthorized();

        var result = await _queueService.PauseVisitAsync(id, actorId, _currentUser.RoleCode ?? string.Empty,
            request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpPost("{id:int}/resume")]
    [Authorize(Policy = AppPolicies.QueueStatusUpdate)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(QueueEntryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ResumeVisit(int id, [FromBody] ResumeVisitRequest request,
        [FromServices] ResumeVisitRequestValidator validator, CancellationToken ct)
    {
        if (id <= 0) return Failure(Error.Validation);
        var validation = await validator.ValidateAsync(request, ct);
        if (!validation.IsValid) return validation.ToBadRequestObjectResult();
        if (_currentUser.UserId is not int actorId) return Unauthorized();

        var result = await _queueService.ResumeVisitAsync(id, actorId, _currentUser.RoleCode ?? string.Empty,
            request, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return result.IsFailure ? Failure(result.Error) : Ok(result.Value);
    }

    [HttpGet("display")]
    [HttpGet("public-monitor")]
    [AllowAnonymous]
    [EnableRateLimiting(QueueVoiceRateLimits.Policy)]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType(typeof(PublicQueueMonitorResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> GetPublicDisplay(
        [FromQuery(Name = QueueVoiceRateLimits.NumberQuery)] string? queueNumber,
        [FromQuery(Name = QueueVoiceRateLimits.ExpiryQuery)] string? expiresAtUtc,
        [FromServices] IQueueVoiceSynthesizer voice, [FromServices] VietnamClock clock, CancellationToken ct)
    {
        if (!QueueVoiceRateLimits.RequestsVoice(Request))
            return Ok((await _queueService.GetPublicQueueDisplayAsync(ct)).Value);

        if (Request.Query[QueueVoiceRateLimits.NumberQuery].Count != 1 || Request.Query[QueueVoiceRateLimits.ExpiryQuery].Count != 1 ||
            queueNumber is not { Length: >= 5 and <= 12 } || expiresAtUtc is not { Length: <= 40 } ||
            !DateTimeOffset.TryParse(expiresAtUtc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var expiry))
            return BadRequest();

        var call = await FindActiveCallAsync(queueNumber, expiry.UtcDateTime, ct);
        if (call is null)
            return NotFound();

        var name = string.Join(" ", call.MaskedPatientName.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(part => !part.Contains('*')));
        var patientName = name.Length == 0 || name.Equals("Bệnh nhân", StringComparison.OrdinalIgnoreCase)
            ? string.Empty : $", {name}";
        var roomName = call.RoomName?.Trim();
        if (roomName?.StartsWith("Phòng ", StringComparison.OrdinalIgnoreCase) == true)
            roomName = roomName[5..].Trim();
        var room = string.IsNullOrEmpty(roomName) ? string.Empty : $", vào phòng {roomName}";
        var announcement = $"Mời bệnh nhân số {call.QueueNumberDisplay}{patientName}{room}.";
        var audio = await voice.SynthesizeAsync(announcement, call.ExpiresAtUtc - clock.UtcNow, ct);
        if (audio is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        // A call may be withdrawn while the provider prepares the clip.
        if (await FindActiveCallAsync(queueNumber, expiry.UtcDateTime, ct) is null)
            return NotFound();

        return File(audio, "audio/mpeg");
    }

    private async Task<PublicQueueItemResponse?> FindActiveCallAsync(string queueNumber, DateTime expiry, CancellationToken ct)
        => (await _queueService.GetPublicQueueDisplayAsync(ct)).Value!.InConsultation
            .FirstOrDefault(call => call.QueueNumberDisplay == queueNumber && call.ExpiresAtUtc == expiry);

    private static IActionResult Failure(Error error)
    {
        var statusCode = error.Code switch
        {
            "GEN_001" or "CHK_001" or "CHK_008" or "APP_001" => StatusCodes.Status404NotFound,
            "GEN_002" or "CHK_004" => StatusCodes.Status403Forbidden,
            "BIL_012" or "BIL_013" or "MST065" or "MST066" or "CHK_002" or "CHK_009" or "CHK_010" or "CHK_011" or "CHK_012" or "CHK_013" or "CHK_014" or "CHK_015" or "CHK_016" or "PAT_090" or "PAT_091" or "APP_008" => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest,
        };

        return error.ToActionResult(statusCode);
    }
}
