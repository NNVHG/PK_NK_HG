using System.Text.Json;
using Dental.Application.Common;
using Dental.Application.Features.Queue.DTOs;
using Dental.Application.Interfaces;
using Dental.Application.Features.MOD_PAT;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;

namespace Dental.Application.Features.Queue.Services;

public sealed class QueueService
{
    private static readonly TimeSpan PublicCallLifetime = TimeSpan.FromSeconds(15);

    private readonly IQueueRepository _queueRepository;
    private readonly IAppointmentRepository _appointmentRepository;
    private readonly IPatientRepository _patientRepository;
    private readonly IVisitRepository _visitRepository;
    private readonly IInvoiceRepository _invoiceRepository;
    private readonly IUserRepository _userRepository;
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditLogger _auditLogger;
    private readonly VietnamClock _vietnamClock;
    private readonly IInvoiceDraftGenerator _invoiceDraft;
    private readonly IVisitChairCoordinator _visitChairs;
    private readonly IPasswordHasher? _passwordHasher;
    private readonly IKeyedIdentityHasher? _identityHasher;
    private readonly IPatientGuardianRepository? _guardianRepository;

    public QueueService(
        IQueueRepository queueRepository,
        IAppointmentRepository appointmentRepository,
        IPatientRepository patientRepository,
        IVisitRepository visitRepository,
        IInvoiceRepository invoiceRepository,
        IUserRepository userRepository,
        IUnitOfWork unitOfWork,
        IAuditLogger auditLogger,
        VietnamClock vietnamClock,
        IInvoiceDraftGenerator invoiceDraft, IVisitChairCoordinator visitChairs, IPasswordHasher? passwordHasher = null,
        IKeyedIdentityHasher? identityHasher = null,
        IPatientGuardianRepository? guardianRepository = null)
    {
        _queueRepository = queueRepository;
        _appointmentRepository = appointmentRepository;
        _patientRepository = patientRepository;
        _visitRepository = visitRepository;
        _invoiceRepository = invoiceRepository;
        _userRepository = userRepository;
        _unitOfWork = unitOfWork;
        _auditLogger = auditLogger;
        _vietnamClock = vietnamClock;
        _invoiceDraft = invoiceDraft; _visitChairs = visitChairs;
        _passwordHasher = passwordHasher;
        _identityHasher = identityHasher;
        _guardianRepository = guardianRepository;
    }

    public async Task<Result<OutstandingDebtResponse>> GetOutstandingDebtAsync(int patientId, CancellationToken ct = default)
    {
        var patient = await _patientRepository.GetByIdAsync(patientId, ct);
        if (patient is null)
            return Result<OutstandingDebtResponse>.Failure(Error.NotFound);
        if (!patient.IsActive)
            return Result<OutstandingDebtResponse>.Failure(Error.PatientInactive);

        var debt = await _invoiceRepository.GetOutstandingDebtForPatientAsync(patientId, ct);
        return Result<OutstandingDebtResponse>.Success(new(debt.TotalOutstandingDebt, debt.InvoiceCodes));
    }

    public async Task<Result<OpenCheckInEntry[]>> GetOpenCheckInEntriesAsync(int[] patientIds, CancellationToken ct = default)
    {
        if (patientIds.Length is < 1 or > 100 || patientIds.Any(id => id <= 0))
            return Result<OpenCheckInEntry[]>.Failure(Error.Validation);

        var cutoff = QueueExpiryRules.LastExpiredDate(_vietnamClock.Now);
        var entries = await _queueRepository.GetOpenQueueEntriesForPatientsAsync(patientIds.Distinct().ToArray(), ct);
        var open = entries.Where(entry => !QueueExpiryRules.IsExpired(entry, cutoff))
            .OrderByDescending(entry => entry.QueueDate)
            .ThenByDescending(entry => entry.QueueEntryId)
            .DistinctBy(entry => entry.PatientId)
            .Select(entry => new OpenCheckInEntry(entry.PatientId, entry.QueueEntryId, entry.QueueNumber, entry.QueueDate))
            .ToArray();
        return Result<OpenCheckInEntry[]>.Success(open);
    }

    public async Task<Result<QueueEntryResponse>> CheckInAsync(
        int actorUserId, CheckInRequest request, string? ipAddress, CancellationToken ct = default)
    {
        if (actorUserId <= 0) return Result<QueueEntryResponse>.Failure(Error.Validation);
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(
                transactionCt => CheckInCoreAsync(actorUserId, request, ipAddress, transactionCt), ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }

    private async Task<Result<QueueEntryResponse>> CheckInCoreAsync(
        int actorUserId, CheckInRequest request, string? ipAddress, CancellationToken ct)
    {
        if (request.PatientId == 0 && request.AppointmentId is > 0)
            return await CheckInGuestOnlineAppointmentCoreAsync(actorUserId, request, ipAddress, ct);

        var patient = await _patientRepository.GetByIdAsync(request.PatientId, ct);
        if (patient is null)
            return Result<QueueEntryResponse>.Failure(Error.NotFound);
        if (!patient.IsActive)
            return Result<QueueEntryResponse>.Failure(Error.PatientInactive);

        var today = _vietnamClock.Today;

        // Validate all preconditions before staging any cancellation or appointment change.
        var openQueueEntries = await _queueRepository.GetOpenQueueEntriesForPatientAsync(request.PatientId, ct);
        var cutoff = QueueExpiryRules.LastExpiredDate(_vietnamClock.Now);
        var expired = openQueueEntries.Where(e => QueueExpiryRules.IsExpired(e, cutoff)).ToArray();
        if (openQueueEntries.Any(e => !QueueExpiryRules.IsExpired(e, cutoff)))
            return Result<QueueEntryResponse>.Failure(Error.QueueEntryAlreadyOpen);
        var expiringVisitIds = expired.Select(e => e.Visit!.VisitId).ToArray();
        var hasOtherOpenVisit = expired.Length == 0
            ? await _visitRepository.HasOpenVisitAsync(request.PatientId, ct)
            : await _visitRepository.HasOtherOpenVisitAsync(request.PatientId, expiringVisitIds, ct);
        if (hasOtherOpenVisit) return Result<QueueEntryResponse>.Failure(Error.VisitAlreadyOpen);

        // Xử lý lịch hẹn và tính độ ưu tiên (DL-046 & DL-054)
        var isPriority = false;
        Appointment? appointment = null;
        if (request.AppointmentId.HasValue)
        {
            appointment = await _appointmentRepository.GetByIdAsync(request.AppointmentId.Value, ct);
            var isUnlinkedOnlineAppointment = appointment is not null && !appointment.PatientId.HasValue && appointment.Source == "Online";
            if (appointment is null || (appointment.PatientId != request.PatientId && !isUnlinkedOnlineAppointment))
                return Result<QueueEntryResponse>.Failure(Error.AppointmentNotFound);

            if (isUnlinkedOnlineAppointment &&
                (!string.Equals(appointment.GuestFullName?.Trim(), patient.FullName.Trim(), StringComparison.OrdinalIgnoreCase) ||
                 appointment.GuestDateOfBirth != patient.DateOfBirth ||
                 !string.Equals(appointment.GuestPhone?.Trim(), patient.Phone.Trim(), StringComparison.Ordinal)))
            {
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Họ tên, ngày sinh hoặc số điện thoại của hồ sơ không khớp lịch hẹn. Hãy đối chiếu lại trước khi gắn hồ sơ.");
            }

            if (appointment.AppointmentDate != today)
                return Result<QueueEntryResponse>.Failure(Error.AppointmentCannotCheckIn);

            if (appointment.Status != AppointmentStatuses.Scheduled)
                return Result<QueueEntryResponse>.Failure(Error.AppointmentCannotCheckIn);

            var scheduledDateTime = appointment.AppointmentDate.ToDateTime(appointment.SlotTime);
            var nowVietnam = _vietnamClock.Now;
            isPriority = nowVietnam >= scheduledDateTime.AddMinutes(-30) &&
                         nowVietnam <= scheduledDateTime.AddMinutes(15);

        }

        if (request.DentistId.HasValue)
        {
            var dentist = await _userRepository.FindByIdAsync(request.DentistId.Value, ct);
            if (dentist is null || !dentist.IsActive || dentist.Role?.RoleCode != RoleCodes.Dentist)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Nha sĩ được chọn không hợp lệ hoặc không hoạt động.");
        }

        var citizenIdChanged = false;
        var identityVerified = false;
        var documentType = request.DocumentType ?? IdentityDocumentType.CitizenId;
        var hasIdentityDocumentInput = !string.IsNullOrWhiteSpace(request.CitizenId) ||
            request.DocumentType.HasValue || !string.IsNullOrWhiteSpace(request.NationalityCode);
        var isChild = PatientAccountAge.IsUnderMinimumAge(patient.DateOfBirth, today);
        if (isChild)
        {
            if (hasIdentityDocumentInput)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Trẻ dưới 14 tuổi không cần và không sử dụng giấy tờ định danh riêng khi tiếp đón.");

            var phone = request.Phone?.Trim();
            if (phone is not { Length: 10 } || phone[0] != '0' || phone.Any(c => c is < '0' or > '9') ||
                !string.Equals(patient.Phone, phone, StringComparison.Ordinal))
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Số điện thoại liên hệ của người giám hộ không khớp hồ sơ. Hãy đối chiếu tại quầy.");

            var guardianName = request.GuardianFullName?.Trim();
            var guardianRelationship = request.GuardianRelationship?.Trim();
            if (!request.GuardianVerifiedAtCounter || guardianName is not { Length: >= 2 and <= 100 } ||
                guardianName.Any(char.IsControl) || string.IsNullOrWhiteSpace(guardianRelationship) || guardianRelationship.Length > 50)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Vui lòng ghi nhận họ tên, quan hệ và xác nhận đã đối chiếu người giám hộ trực tiếp tại quầy.");

            var guardianNote = $"Người giám hộ đã xác minh tại quầy: {guardianName} ({guardianRelationship})";
            var receptionNotes = string.IsNullOrWhiteSpace(request.Notes)
                ? guardianNote
                : $"{request.Notes.Trim()} | {guardianNote}";
            if (receptionNotes.Length > 500)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Ghi chú tiếp đón quá dài khi kèm thông tin người giám hộ. Vui lòng rút gọn ghi chú.");
            request = request with { Notes = receptionNotes };
        }
        else
        {
            if (!hasIdentityDocumentInput)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Vui lòng đối chiếu CCCD hoặc hộ chiếu của người bệnh trước khi tiếp đón.");

            // DL-367: đối soát giấy tờ và số liên hệ tại quầy; chỉ lưu HMAC và số đã che.
            var identifier = request.CitizenId?.Trim() ?? string.Empty;
            var nationalityCode = request.NationalityCode?.Trim().ToUpperInvariant();
            var documentName = documentType == IdentityDocumentType.Passport ? "Hộ chiếu" : "CCCD";
            var validDocument = documentType switch
            {
                IdentityDocumentType.CitizenId => identifier.Length == 12 && identifier.All(c => c is >= '0' and <= '9') &&
                    string.IsNullOrWhiteSpace(nationalityCode),
                IdentityDocumentType.Passport => identifier.Length is >= 6 and <= 12 &&
                    identifier.All(char.IsAsciiLetterOrDigit) && nationalityCode is { Length: 2 or 3 } &&
                    nationalityCode.All(char.IsAsciiLetter),
                _ => false
            };
            if (!validDocument ||
                string.IsNullOrWhiteSpace(request.Phone) || request.Phone.Length != 10 || request.Phone.Any(c => c is < '0' or > '9') ||
                !string.Equals(patient.Phone, request.Phone.Trim(), StringComparison.Ordinal))
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    $"{documentName} hoặc số điện thoại không khớp hồ sơ. Hãy đối soát thông tin trước khi check-in.");

            if (_identityHasher is null) return Result<QueueEntryResponse>.Failure(Error.ServerError);
            var citizenIdHash = _identityHasher.Hash(identifier, documentType, nationalityCode);
            if (patient.CitizenIdHash is not null && !_identityHasher.Matches(patient.CitizenIdHash, identifier, documentType, nationalityCode))
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    $"{documentName} không khớp hồ sơ. Hãy đối soát thông tin trước khi check-in.");

            if (patient.UserId.HasValue)
            {
                var owner = await _userRepository.FindByIdAsync(patient.UserId.Value, ct);
                if (owner is null || !owner.IsActive || owner.Role?.RoleCode != RoleCodes.Patient)
                    return Result<QueueEntryResponse>.Failure(Error.Conflict);
            }
            else
            {
                var patientRole = await _userRepository.FindRoleByCodeAsync(RoleCodes.Patient, ct);
                if (patientRole is null || _passwordHasher is null)
                    return Result<QueueEntryResponse>.Failure(Error.Conflict);
            }

            identityVerified = true;
            if (patient.CitizenIdHash is null || patient.CitizenIdHash != citizenIdHash ||
                patient.DocumentType != documentType || patient.IssuingCountryCode != nationalityCode ||
                patient.HashScheme != IdentityHashScheme.HmacCanonical ||
                patient.IdentityKeyVersion != IdentityDocumentConstants.CurrentHmacKeyVersion)
            {
                var duplicate = await _patientRepository.FindByCitizenIdHashAsync(citizenIdHash, patient.PatientId, ct);
                if (documentType == IdentityDocumentType.CitizenId)
                    duplicate ??= await _patientRepository.FindByCitizenIdHashAsync(CitizenIdIdentity.Hash(identifier), patient.PatientId, ct);
                if (duplicate is not null)
                    return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                        $"{documentName} đã liên kết với hồ sơ khác. Hãy đối soát thông tin trước khi check-in.");
                patient.CitizenIdHash = citizenIdHash;
                patient.CitizenIdMasked = _identityHasher.Mask(identifier, documentType);
                patient.DocumentType = documentType;
                patient.IssuingCountryCode = nationalityCode;
                patient.HashScheme = IdentityHashScheme.HmacCanonical;
                patient.IdentityKeyVersion = IdentityDocumentConstants.CurrentHmacKeyVersion;
                patient.CitizenIdVersion++;
                patient.UpdatedAt = _vietnamClock.UtcNow;
                citizenIdChanged = true;
            }
        }

        foreach (var entry in expired)
        {
            var history = QueueExpiryRules.Cancel(entry, actorUserId, _vietnamClock.UtcNow,
                "Tự động đóng lượt chưa khám từ ngày trước khi bệnh nhân tiếp đón mới (DL-381)");
            await _queueRepository.AddStatusHistoryAsync(history, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            await _auditLogger.LogRequiredAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId, actorUserId,
                JsonSerializer.Serialize(new { action = "ExpireUnstarted", source = "CheckIn", fromStatus = (int?)history.FromStatus,
                    toStatus = (int)history.ToStatus, visitId = entry.VisitId }), ipAddress, ct);
        }
        if (appointment is not null)
        {
            if (!appointment.PatientId.HasValue)
            {
                appointment.PatientId = patient.PatientId;
                appointment.ReviewedByUserId = actorUserId;
            }
            appointment.Status = AppointmentStatuses.CheckedIn;
            appointment.UpdatedAt = _vietnamClock.UtcNow;
        }
        if (citizenIdChanged)
            await _auditLogger.LogRequiredAsync(AuditActions.PatientUpdated, "Patient", patient.PatientId, actorUserId,
                JsonSerializer.Serialize(new { changedFields = new[] { nameof(patient.CitizenIdHash), nameof(patient.CitizenIdMasked) }, source = "CheckInIdentityVerification" }),
                ipAddress, ct);
        var patientAccountCreated = false;
        if (identityVerified)
        {
            var accountResult = await EnsurePatientAccountAsync(patient, documentType, actorUserId, ipAddress, ct);
            if (accountResult.IsFailure) return Result<QueueEntryResponse>.Failure(accountResult.Error);
            patientAccountCreated = accountResult.Value;
        }
        return await CreateCheckInAsync(actorUserId, request, today, isPriority, patientAccountCreated, ipAddress, ct);
    }

    /// <summary>
    /// DL-385: Tiếp đón khách đặt lịch trực tuyến chưa có hồ sơ/tài khoản trực tiếp từ Lịch Hẹn Chờ Đến.
    /// Thu nhận CCCD (hoặc xác minh giám hộ cho trẻ &lt; 14), tạo hồ sơ + tài khoản (người lớn), gắn lịch hẹn và cấp số trong 1 giao dịch.
    /// </summary>
    private async Task<Result<QueueEntryResponse>> CheckInGuestOnlineAppointmentCoreAsync(
        int actorUserId, CheckInRequest request, string? ipAddress, CancellationToken ct)
    {
        var today = _vietnamClock.Today;
        var appointment = await _appointmentRepository.GetByIdAsync(request.AppointmentId!.Value, ct);
        if (appointment is null || appointment.Source != "Online")
            return Result<QueueEntryResponse>.Failure(Error.AppointmentNotFound);
        if (appointment.PatientId.HasValue)
            return Result<QueueEntryResponse>.Failure(
                appointment.Status == AppointmentStatuses.CheckedIn ? Error.QueueEntryAlreadyOpen : Error.AppointmentNotFound);

        if (appointment.AppointmentDate != today || appointment.Status != AppointmentStatuses.Scheduled)
            return Result<QueueEntryResponse>.Failure(Error.AppointmentCannotCheckIn);

        if (request.DentistId.HasValue)
        {
            var dentist = await _userRepository.FindByIdAsync(request.DentistId.Value, ct);
            if (dentist is null || !dentist.IsActive || dentist.Role?.RoleCode != RoleCodes.Dentist)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Nha sĩ được chọn không hợp lệ hoặc không hoạt động.");
        }

        var fullName = (string.IsNullOrWhiteSpace(request.FullName) ? appointment.GuestFullName : request.FullName)?.Trim();
        if (fullName is not { Length: >= 2 and <= 100 } || fullName.Any(char.IsControl))
            return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Họ tên người bệnh không hợp lệ (2–100 ký tự).");

        if (string.Equals(appointment.Source, "Online", StringComparison.OrdinalIgnoreCase) &&
            appointment.GuestDateOfBirth is { } bookedDateOfBirth &&
            request.DateOfBirth is { } verifiedDateOfBirth && bookedDateOfBirth != verifiedDateOfBirth)
            return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                "Ngày sinh không khớp lịch trực tuyến. Hãy tiếp đón theo luồng khách đến trực tiếp.");

        var dob = request.DateOfBirth ?? appointment.GuestDateOfBirth;
        if (!dob.HasValue || dob.Value < new DateOnly(1900, 1, 1) || dob.Value > today)
            return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Ngày sinh người bệnh không hợp lệ.");

        var rawGender = (string.IsNullOrWhiteSpace(request.Gender) ? appointment.GuestGender : request.Gender)?.Trim();
        var gender = string.Equals(rawGender, "Male", StringComparison.OrdinalIgnoreCase) || string.Equals(rawGender, "Nam", StringComparison.OrdinalIgnoreCase)
            ? "Male"
            : string.Equals(rawGender, "Female", StringComparison.OrdinalIgnoreCase) || string.Equals(rawGender, "Nữ", StringComparison.OrdinalIgnoreCase)
                ? "Female"
                : "Other";

        var phone = (string.IsNullOrWhiteSpace(request.Phone) ? appointment.GuestPhone : request.Phone)?.Trim();
        if (phone is not { Length: 10 } || phone[0] != '0' || phone.Any(c => c is < '0' or > '9'))
            return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Số điện thoại phải gồm 10 chữ số và bắt đầu bằng 0.");

        var email = string.IsNullOrWhiteSpace(request.Email) ? appointment.GuestEmail : request.Email.Trim();
        if (email is { Length: > 100 })
            return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Email không được vượt quá 100 ký tự.");

        var address = string.IsNullOrWhiteSpace(request.Address) ? null : request.Address.Trim();
        if (address is { Length: > 200 })
            return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Địa chỉ không được vượt quá 200 ký tự.");

        var documentType = request.DocumentType ?? IdentityDocumentType.CitizenId;
        var hasIdentityDocumentInput = !string.IsNullOrWhiteSpace(request.CitizenId) ||
            request.DocumentType.HasValue || !string.IsNullOrWhiteSpace(request.NationalityCode);
        var isChild = PatientAccountAge.IsUnderMinimumAge(dob.Value, today);

        Dental.Domain.Entities.Patient patient;
        var identityVerified = false;
        if (isChild)
        {
            if (hasIdentityDocumentInput)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Trẻ dưới 14 tuổi không cần và không sử dụng giấy tờ định danh riêng khi tiếp đón.");

            var guardianName = request.GuardianFullName?.Trim();
            var guardianRelationship = request.GuardianRelationship?.Trim();
            if (!request.GuardianVerifiedAtCounter || guardianName is not { Length: >= 2 and <= 100 } ||
                guardianName.Any(char.IsControl) || string.IsNullOrWhiteSpace(guardianRelationship) || guardianRelationship.Length > 50)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Vui lòng ghi nhận họ tên, quan hệ và xác nhận đã đối chiếu người giám hộ trực tiếp tại quầy.");

            var guardianNote = $"Người giám hộ đã xác minh tại quầy: {guardianName} ({guardianRelationship})";
            var receptionNotes = string.IsNullOrWhiteSpace(request.Notes)
                ? guardianNote
                : $"{request.Notes.Trim()} | {guardianNote}";
            if (receptionNotes.Length > 500)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Ghi chú tiếp đón quá dài khi kèm thông tin người giám hộ. Vui lòng rút gọn ghi chú.");
            request = request with { Notes = receptionNotes };

            var possibleMatches = await _patientRepository.FindPossibleDuplicatesAsync(phone, fullName, dob.Value, ct);
            if (possibleMatches.Any(match => match.DateOfBirth == dob.Value &&
                string.Equals(match.FullName.Trim(), fullName, StringComparison.OrdinalIgnoreCase)))
            {
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Có hồ sơ trẻ trùng thông tin. Hãy tìm và chọn đúng hồ sơ sau khi đối chiếu người giám hộ.");
            }

            patient = new Dental.Domain.Entities.Patient
            {
                FullName = fullName,
                DateOfBirth = dob.Value,
                Gender = gender,
                Phone = phone,
                Email = email,
                Address = address,
                IsActive = true,
                CreatedAt = _vietnamClock.UtcNow
            };
            await _patientRepository.AddAsync(patient, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            await _auditLogger.LogRequiredAsync(
                AuditActions.PatientCreated,
                "Patient",
                patient.PatientId,
                actorUserId,
                JsonSerializer.Serialize(new { source = "GuestAppointmentCheckInChild", appointmentId = appointment.AppointmentId, decision = "DL-385" }),
                ipAddress,
                ct);
        }
        else
        {
            if (!hasIdentityDocumentInput)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    "Vui lòng cung cấp CCCD hoặc hộ chiếu của người bệnh trước khi tạo hồ sơ và tiếp đón.");

            var identifier = request.CitizenId?.Trim() ?? string.Empty;
            var nationalityCode = request.NationalityCode?.Trim().ToUpperInvariant();
            var documentName = documentType == IdentityDocumentType.Passport ? "Hộ chiếu" : "CCCD";
            var validDocument = documentType switch
            {
                IdentityDocumentType.CitizenId => identifier.Length == 12 && identifier.All(c => c is >= '0' and <= '9') &&
                    string.IsNullOrWhiteSpace(nationalityCode),
                IdentityDocumentType.Passport => identifier.Length is >= 6 and <= 12 &&
                    identifier.All(char.IsAsciiLetterOrDigit) && nationalityCode is { Length: 2 or 3 } &&
                    nationalityCode.All(char.IsAsciiLetter),
                _ => false
            };
            if (!validDocument)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code,
                    $"{documentName} không hợp lệ. Hãy đối soát giấy tờ định danh trước khi tiếp đón.");

            if (_identityHasher is null) return Result<QueueEntryResponse>.Failure(Error.ServerError);
            var citizenIdHash = _identityHasher.Hash(identifier, documentType, nationalityCode);
            var duplicate = await _patientRepository.FindByCitizenIdHashAsync(citizenIdHash, null, ct);
            if (documentType == IdentityDocumentType.CitizenId)
                duplicate ??= await _patientRepository.FindByCitizenIdHashAsync(CitizenIdIdentity.Hash(identifier), null, ct);
            if (duplicate is not null)
                return await CheckInCoreAsync(actorUserId, request with { PatientId = duplicate.PatientId, Phone = phone }, ipAddress, ct);

            var patientRole = await _userRepository.FindRoleByCodeAsync(RoleCodes.Patient, ct);
            if (patientRole is null || _passwordHasher is null)
                return Result<QueueEntryResponse>.Failure(Error.Conflict);

            var keyVersion = _identityHasher.CurrentVersion > 0
                ? _identityHasher.CurrentVersion
                : IdentityDocumentConstants.CurrentHmacKeyVersion;

            patient = new Dental.Domain.Entities.Patient
            {
                FullName = fullName,
                DateOfBirth = dob.Value,
                Gender = gender,
                Phone = phone,
                Email = email,
                Address = address,
                CitizenIdHash = citizenIdHash,
                CitizenIdMasked = _identityHasher.Mask(identifier, documentType),
                DocumentType = documentType,
                IssuingCountryCode = nationalityCode,
                HashScheme = IdentityHashScheme.HmacCanonical,
                IdentityKeyVersion = keyVersion,
                CitizenIdVersion = 1,
                IsActive = true,
                CreatedAt = _vietnamClock.UtcNow
            };
            await _patientRepository.AddAsync(patient, ct);
            await _unitOfWork.SaveChangesAsync(ct);

            await _auditLogger.LogRequiredAsync(
                AuditActions.PatientCreated,
                "Patient",
                patient.PatientId,
                actorUserId,
                JsonSerializer.Serialize(new { source = "GuestAppointmentCheckIn", appointmentId = appointment.AppointmentId, documentType = documentType.ToString(), decision = "DL-385" }),
                ipAddress,
                ct);

            identityVerified = true;
        }

        var scheduledDateTime = appointment.AppointmentDate.ToDateTime(appointment.SlotTime);
        var nowVietnam = _vietnamClock.Now;
        var isPriority = nowVietnam >= scheduledDateTime.AddMinutes(-30) &&
                         nowVietnam <= scheduledDateTime.AddMinutes(15);

        var patientAccountCreated = false;
        if (identityVerified)
        {
            var accountResult = await EnsurePatientAccountAsync(patient, documentType, actorUserId, ipAddress, ct);
            if (accountResult.IsFailure) return Result<QueueEntryResponse>.Failure(accountResult.Error);
            patientAccountCreated = accountResult.Value;
        }

        appointment.PatientId = patient.PatientId;
        appointment.Status = AppointmentStatuses.CheckedIn;
        appointment.ReviewedByUserId = actorUserId;
        appointment.CreatedAccount = patientAccountCreated;
        appointment.UpdatedAt = _vietnamClock.UtcNow;

        return await CreateCheckInAsync(
            actorUserId,
            request with { PatientId = patient.PatientId },
            today,
            isPriority,
            patientAccountCreated,
            ipAddress,
            ct);
    }

      private async Task<Result<bool>> EnsurePatientAccountAsync(Dental.Domain.Entities.Patient patient, IdentityDocumentType documentType, int actorUserId, string? ipAddress, CancellationToken ct)
      {
          if (patient.UserId.HasValue)
          {
              var owner = await _userRepository.FindByIdAsync(patient.UserId.Value, ct);
              if (owner is null || !owner.IsActive || owner.Role?.RoleCode != RoleCodes.Patient)
                  return Result<bool>.Failure(Error.Conflict);
              return Result<bool>.Success(false); // Existing Patient account remains attached to this profile.
          }

          var patientRole = await _userRepository.FindRoleByCodeAsync(RoleCodes.Patient, ct);
          if (patientRole is null || _passwordHasher is null) return Result<bool>.Failure(Error.Conflict);
          var now = _vietnamClock.UtcNow;
          var account = new User
          {
              Phone = patient.Phone,
              PasswordHash = _passwordHasher.Hash(patient.Phone),
              LoginByCitizenId = true,
              RequiresPhoneActivation = true,
              FullName = patient.FullName,
              Email = patient.Email,
              DateOfBirth = patient.DateOfBirth,
              Gender = patient.Gender,
              RoleId = patientRole.RoleId,
              IsActive = true,
              CreatedAt = now,
              UpdatedAt = now
          };
          await _userRepository.AddAsync(account, ct);
          await _unitOfWork.SaveChangesAsync(ct);
          patient.UserId = account.UserId;
          patient.UpdatedAt = now;
          await _unitOfWork.SaveChangesAsync(ct);

          await _auditLogger.LogRequiredAsync("MOD_AUTH_PATIENT_ACCOUNT_CREATED", "User", account.UserId, actorUserId,
              JsonSerializer.Serialize(new { patientId = patient.PatientId, activationRequired = true, loginIdentifier = documentType.ToString() }),
              ipAddress, ct);
          return Result<bool>.Success(true);
      }

    private async Task<Result<QueueEntryResponse>> CreateCheckInAsync(
        int actorUserId,
        CheckInRequest request,
        DateOnly today,
        bool isPriority,
        bool patientAccountCreated,
        string? ipAddress,
        CancellationToken ct)
    {
        var visit = new Visit
        {
            PatientId = request.PatientId,
            Status = VisitStatuses.Created,
            DentistId = null,
            CreatedByUserId = actorUserId,
            CreatedAt = _vietnamClock.UtcNow
        };

        await _visitRepository.AddAsync(visit, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var nextNumber = await _queueRepository.GetNextQueueNumberAsync(today, ct);
        var entry = new QueueEntry
        {
            PatientId = request.PatientId, AppointmentId = request.AppointmentId, DentistId = request.DentistId,
            VisitId = visit.VisitId, QueueDate = today, QueueNumber = nextNumber, IsPriority = isPriority,
            CheckInTime = _vietnamClock.UtcNow, Status = QueueStatus.Waiting, Notes = request.Notes?.Trim(), CreatedAt = _vietnamClock.UtcNow
        };
        await _queueRepository.AddAsync(entry, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var history = new QueueStatusHistory
        {
            QueueEntryId = entry.QueueEntryId,
            FromStatus = null,
            ToStatus = QueueStatus.Waiting,
            ChangedByUserId = actorUserId,
            ChangedAt = _vietnamClock.UtcNow,
            Reason = isPriority ? "Tiếp đón check-in (Ưu tiên đúng giờ)" : "Tiếp đón check-in"
        };

        await _queueRepository.AddStatusHistoryAsync(history, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditLogger.LogRequiredAsync(
            action: AuditActions.QueueCheckedIn,
            entityType: "QueueEntry",
            entityId: entry.QueueEntryId,
            userId: actorUserId,
            detail: JsonSerializer.Serialize(new
            {
                changedFields = new[]
                {
                    nameof(QueueEntry.QueueNumber),
                    nameof(QueueEntry.IsPriority),
                    nameof(QueueEntry.Status),
                    nameof(QueueEntry.VisitId)
                }
            }),
            ipAddress: ipAddress,
            ct: ct);

        var createdEntry = await _queueRepository.GetByIdAsync(entry.QueueEntryId, ct);
        var response = await ToResponseAsync(createdEntry ?? entry, ct);
        return Result<QueueEntryResponse>.Success(response with { PatientAccountCreated = patientAccountCreated });
    }

    public async Task<Result<QueueEntryResponse>> CancelWaitingAsync(
        int queueEntryId, int actorUserId, string actorRole, CancelWaitingRequest request,
        string? ipAddress, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Receptionist))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || !request.Confirmed || request.Reason?.Length > 500)
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);
                // This action only cancels the pre-consultation check-in, never an imaging return or clinical Visit.
                if (entry.QueueDate != _vietnamClock.Today || entry.Status != QueueStatus.Waiting ||
                    entry.Visit is null || entry.Visit.Status != VisitStatuses.Created || entry.Visit.IsLocked ||
                    entry.Visit.StartedAt.HasValue)
                    return Result<QueueEntryResponse>.Failure(Error.QueueWaitingCancellationBlocked);
                var now = DateTime.UtcNow;
                entry.Status = QueueStatus.Cancelled; entry.UpdatedAt = now;
                entry.Visit.Status = VisitStatuses.Cancelled; entry.Visit.EndedAt = now; entry.Visit.UpdatedAt = now;
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId, FromStatus = QueueStatus.Waiting, ToStatus = QueueStatus.Cancelled,
                    ChangedByUserId = actorUserId, ChangedAt = now,
                    Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim()
                }, transactionCt);
                await _unitOfWork.SaveChangesAsync(transactionCt);
                await _auditLogger.LogAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId, actorUserId,
                    JsonSerializer.Serialize(new { action = "CancelWaiting", fromStatus = (int)QueueStatus.Waiting,
                        toStatus = (int)QueueStatus.Cancelled, visitId = entry.VisitId }), ipAddress, transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException)
        { return Result<QueueEntryResponse>.Failure(Error.QueueWaitingCancellationConcurrent); }
    }

    // §1.6: Pause visit, release room/chair, keep VisitId, ticket number and position.
    public async Task<Result<QueueEntryResponse>> PauseVisitAsync(
        int queueEntryId, int actorUserId, string actorRole, PauseVisitRequest request,
        string? ipAddress, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Dentist))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || actorUserId <= 0 || !request.Confirmed || request.Reason?.Length > 500)
            return Result<QueueEntryResponse>.Failure(Error.Validation);

        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);

                var transition = QueueStateMachine.ValidateTransition(entry.Status, QueueStatus.Paused, actorRole);
                if (transition.IsFailure) return Result<QueueEntryResponse>.Failure(transition.Error);

                if (entry.QueueDate != _vietnamClock.Today || entry.Visit is null || entry.Visit.IsLocked ||
                    entry.Visit.Status != VisitStatuses.InProgress)
                    return Result<QueueEntryResponse>.Failure(Error.QueueInvalidStateTransition);

                if (actorRole == RoleCodes.Dentist && entry.DentistId != actorUserId)
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);

                var previousRoomId = entry.Visit.RoomId;
                var release = await _visitChairs.ReleaseAsync(entry.Visit, actorUserId, transactionCt);
                if (release.IsFailure) return Result<QueueEntryResponse>.Failure(release.Error);

                var now = DateTime.UtcNow;
                var previousStatus = entry.Status;
                entry.Status = QueueStatus.Paused;
                entry.UpdatedAt = now;
                entry.Visit.RoomId = null;
                entry.Visit.UpdatedAt = now;

                var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Tạm dừng ca khám (§1.6)" : request.Reason.Trim();
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId,
                    FromStatus = previousStatus,
                    ToStatus = QueueStatus.Paused,
                    ChangedByUserId = actorUserId,
                    ChangedAt = now,
                    Reason = reason
                }, transactionCt);

                await _unitOfWork.SaveChangesAsync(transactionCt);
                await _auditLogger.LogRequiredAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId,
                    actorUserId, JsonSerializer.Serialize(new
                    {
                        action = "PauseVisit",
                        visitId = entry.VisitId,
                        fromStatus = (int)previousStatus,
                        toStatus = (int)QueueStatus.Paused,
                        previousRoomId,
                        reason
                    }), ipAddress, transactionCt);

                var refreshed = await _queueRepository.GetByIdAsync(entry.QueueEntryId, transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(refreshed ?? entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException)
        {
            return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent);
        }
    }

    // §1.6: Resume paused visit, new or original dentist takes over with own room/chair.
    public async Task<Result<QueueEntryResponse>> ResumeVisitAsync(
        int queueEntryId, int actorUserId, string actorRole, ResumeVisitRequest request,
        string? ipAddress, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Dentist))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || actorUserId <= 0 || !request.Confirmed || request.Reason?.Length > 500)
            return Result<QueueEntryResponse>.Failure(Error.Validation);

        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);

                var transition = QueueStateMachine.ValidateTransition(entry.Status, QueueStatus.InConsultation, actorRole);
                if (transition.IsFailure) return Result<QueueEntryResponse>.Failure(transition.Error);

                if (entry.QueueDate != _vietnamClock.Today || entry.Visit is null || entry.Visit.IsLocked ||
                    entry.Visit.Status != VisitStatuses.InProgress)
                    return Result<QueueEntryResponse>.Failure(Error.QueueInvalidStateTransition);

                var targetDentistId = actorRole == RoleCodes.Dentist ? actorUserId : request.DentistId ?? entry.DentistId;
                if (!targetDentistId.HasValue)
                    return Result<QueueEntryResponse>.Failure(Error.QueueDentistRequired);

                var dentist = await _userRepository.FindByIdAsync(targetDentistId.Value, transactionCt);
                if (dentist is null || !dentist.IsActive || dentist.Role?.RoleCode != RoleCodes.Dentist)
                    return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Nha sĩ không hợp lệ hoặc không hoạt động.");

                if (await _visitRepository.HasActiveVisitForDentistAsync(targetDentistId.Value, transactionCt, entry.VisitId ?? entry.Visit.VisitId))
                    return Result<QueueEntryResponse>.Failure(Error.DentistHasActiveVisit);

                // Các lượt tạm dừng từ phiên bản cũ có thể còn giữ vị trí đã nhả.
                var previousRoomId = entry.Visit.RoomId;
                entry.Visit.RoomId = null;
                var allocation = await _visitChairs.AcquireAsync(entry.Visit, targetDentistId.Value, actorUserId, transactionCt);
                if (allocation.IsFailure)
                {
                    entry.Visit.RoomId = previousRoomId;
                    return Result<QueueEntryResponse>.Failure(allocation.Error);
                }

                var now = DateTime.UtcNow;
                var previousStatus = entry.Status;
                var previousDentistId = entry.DentistId;

                entry.Status = QueueStatus.InConsultation;
                entry.DentistId = targetDentistId;
                entry.Dentist = dentist;
                entry.UpdatedAt = now;

                entry.Visit.DentistId = targetDentistId;
                entry.Visit.Dentist = dentist;
                entry.Visit.UpdatedAt = now;

                var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Tiếp tục ca khám (§1.6)" : request.Reason.Trim();
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId,
                    FromStatus = previousStatus,
                    ToStatus = QueueStatus.InConsultation,
                    ChangedByUserId = actorUserId,
                    ChangedAt = now,
                    Reason = reason
                }, transactionCt);

                await _unitOfWork.SaveChangesAsync(transactionCt);
                await _auditLogger.LogRequiredAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId,
                    actorUserId, JsonSerializer.Serialize(new
                    {
                        action = "ResumeVisit",
                        visitId = entry.VisitId,
                        fromStatus = (int)previousStatus,
                        toStatus = (int)QueueStatus.InConsultation,
                        previousDentistId,
                        newDentistId = targetDentistId,
                        roomId = entry.Visit.RoomId,
                        reason
                    }), ipAddress, transactionCt);

                var refreshed = await _queueRepository.GetByIdAsync(entry.QueueEntryId, transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(refreshed ?? entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException)
        {
            return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent);
        }
    }

    public async Task<Result<QueueEntryResponse>> ReturnToWaitingAsync(
        int queueEntryId, int actorUserId, string actorRole, QueueAbsenceRequest request,
        string? ipAddress, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Receptionist or RoleCodes.Dentist))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || actorUserId <= 0 || !request.Confirmed || request.Reason?.Length > 500)
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);
                if (actorRole == RoleCodes.Dentist)
                {
                    var actor = await _userRepository.FindByIdAsync(actorUserId, transactionCt);
                    if (entry.DentistId != actorUserId || actor is null || !actor.IsActive || actor.Role?.RoleCode != RoleCodes.Dentist)
                        return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
                }
                if (entry.QueueDate != _vietnamClock.Today || entry.Status != QueueStatus.Calling || entry.Visit is null ||
                    entry.Visit.Status != VisitStatuses.Created || entry.Visit.IsLocked || entry.Visit.StartedAt.HasValue ||
                    (entry.Visit.DentistId.HasValue && entry.Visit.DentistId != entry.DentistId))
                    return Result<QueueEntryResponse>.Failure(Error.QueueInvalidStateTransition.Code,
                        "Chỉ trả về hàng chờ được lượt đang mời chưa bắt đầu khám trong ngày.");
                var now = _vietnamClock.UtcNow;
                var previousDentistId = entry.DentistId;
                entry.Status = QueueStatus.Waiting;
                entry.DentistId = entry.Visit.DentistId;
                entry.PublicCalledAtUtc = null;
                entry.PublicCalledByUserId = null;
                entry.UpdatedAt = now;
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId,
                    FromStatus = QueueStatus.Calling,
                    ToStatus = QueueStatus.Waiting,
                    ChangedByUserId = actorUserId,
                    ChangedAt = now,
                    Reason = string.IsNullOrWhiteSpace(request.Reason) ? "Trả lượt đang mời về hàng chờ" : request.Reason.Trim()
                }, transactionCt);
                await _unitOfWork.SaveChangesAsync(transactionCt);
                await _auditLogger.LogRequiredAsync(
                    AuditActions.QueueStatusChanged,
                    "QueueEntry",
                    entry.QueueEntryId,
                    actorUserId,
                    JsonSerializer.Serialize(new
                    {
                        action = "ReturnToWaiting",
                        fromStatus = (int)QueueStatus.Calling,
                        toStatus = (int)QueueStatus.Waiting,
                        previousDentistId,
                        visitId = entry.VisitId
                    }),
                    ipAddress,
                    transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }

    // MOD_CHK / DL-126, DL-259: absence never pauses or closes a clinical Visit.
    public async Task<Result<QueueEntryResponse>> ChangeAbsenceAsync(
        int queueEntryId, int actorUserId, string actorRole, bool recall, QueueAbsenceRequest request,
        string? ipAddress, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Receptionist) && (recall || actorRole != RoleCodes.Dentist))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || actorUserId <= 0 || !request.Confirmed || request.Reason?.Length > 500)
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);
                if (actorRole == RoleCodes.Dentist)
                {
                    var actor = await _userRepository.FindByIdAsync(actorUserId, transactionCt);
                    if (entry.DentistId != actorUserId || actor is null || !actor.IsActive || actor.Role?.RoleCode != RoleCodes.Dentist)
                        return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
                }
                var from = recall ? QueueStatus.Skipped : QueueStatus.Calling;
                var target = recall ? QueueStatus.Waiting : QueueStatus.Skipped;
                if (entry.QueueDate != _vietnamClock.Today || entry.Status != from || entry.Visit is null ||
                    entry.Visit.Status != VisitStatuses.Created || entry.Visit.IsLocked || entry.Visit.StartedAt.HasValue ||
                    (entry.Visit.DentistId.HasValue && entry.Visit.DentistId != entry.DentistId))
                    return Result<QueueEntryResponse>.Failure(Error.QueueAbsenceBlocked);
                var now = DateTime.UtcNow;
                entry.Status = target; entry.UpdatedAt = now;
                // Keep patient, appointment, queue number, assigned dentist and the same open Created Visit.
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId, FromStatus = from, ToStatus = target,
                    ChangedByUserId = actorUserId, ChangedAt = now,
                    Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim()
                }, transactionCt);
                await _unitOfWork.SaveChangesAsync(transactionCt);
                await _auditLogger.LogRequiredAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId,
                    actorUserId, JsonSerializer.Serialize(new { action = recall ? "Recall" : "MarkAbsent",
                        fromStatus = (int)from, toStatus = (int)target, visitId = entry.VisitId }), ipAddress, transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }

    private async Task<bool> IsSupportingDentistAsync(int assistantId, int dentistId, CancellationToken ct)
    {
        var actor = await _userRepository.FindByIdAsync(assistantId, ct);
        return actor is { IsActive: true } && actor.Role?.RoleCode == RoleCodes.Assistant &&
            actor.WorkspaceDate == _vietnamClock.Today && actor.WorkspaceDentistId == dentistId;
    }

    private async Task<Result<QueueEntryResponse>> StartSelectedAsync(
        int queueEntryId, int actorUserId, string actorRole, UpdateQueueStatusRequest request,
        string? ipAddress, CancellationToken ct)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Dentist or RoleCodes.Assistant))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || request.DentistId is <= 0)
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        if (actorRole == RoleCodes.Dentist && request.DentistId.HasValue && request.DentistId != actorUserId)
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);
                var transition = QueueStateMachine.ValidateTransition(entry.Status, QueueStatus.InConsultation, actorRole);
                if (transition.IsFailure) return Result<QueueEntryResponse>.Failure(transition.Error);
                var dentistId = actorRole == RoleCodes.Dentist ? actorUserId : request.DentistId ?? entry.DentistId;
                if (actorRole == RoleCodes.Assistant &&
                    (entry.DentistId is not { } assignedDentistId || dentistId != assignedDentistId ||
                     !await IsSupportingDentistAsync(actorUserId, assignedDentistId, transactionCt)))
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
                if (!dentistId.HasValue) return Result<QueueEntryResponse>.Failure(Error.QueueDentistRequired);
                var dentist = await _userRepository.FindByIdAsync(dentistId.Value, transactionCt);
                if (dentist is null || !dentist.IsActive || dentist.Role?.RoleCode != RoleCodes.Dentist)
                    return Result<QueueEntryResponse>.Failure(Error.Validation);
                if (entry.QueueDate != _vietnamClock.Today || entry.Visit is null || entry.Visit.IsLocked ||
                    entry.Visit.Status is not (VisitStatuses.Created or VisitStatuses.InProgress))
                    return Result<QueueEntryResponse>.Failure(Error.QueueInvalidStateTransition);
                if ((entry.DentistId.HasValue && entry.DentistId != dentistId) ||
                    (entry.Visit.DentistId.HasValue && entry.Visit.DentistId != dentistId))
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
                if (await _visitRepository.HasActiveVisitForDentistAsync(dentistId.Value, transactionCt, entry.VisitId ?? entry.Visit.VisitId))
                    return Result<QueueEntryResponse>.Failure(Error.DentistHasActiveVisit);
                var now = DateTime.UtcNow;
                var allocation = await _visitChairs.AcquireAsync(entry.Visit, dentistId.Value, actorUserId, transactionCt);
                if (allocation.IsFailure) return Result<QueueEntryResponse>.Failure(allocation.Error);
                var previousStatus = entry.Status;
                entry.Status = QueueStatus.InConsultation; entry.DentistId = dentistId; entry.UpdatedAt = now;
                entry.Visit.Status = VisitStatuses.InProgress; entry.Visit.DentistId = dentistId;
                entry.Visit.StartedAt ??= now; entry.Visit.UpdatedAt = now;
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId, FromStatus = previousStatus, ToStatus = QueueStatus.InConsultation,
                    ChangedByUserId = actorUserId, ChangedAt = now,
                    Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim()
                }, transactionCt);
                await _unitOfWork.SaveChangesAsync(transactionCt);
                await _auditLogger.LogRequiredAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId, actorUserId,
                    JsonSerializer.Serialize(new { action = "StartSelected", dentistId, visitId = entry.VisitId, roomId = entry.Visit.RoomId,
                        fromStatus = (int)previousStatus, toStatus = (int)QueueStatus.InConsultation }), ipAddress, transactionCt);
                var refreshed = await _queueRepository.GetByIdAsync(entry.QueueEntryId, transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(refreshed ?? entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }
    private async Task<Result<QueueEntryResponse>> RouteImagingAsync(
        int queueEntryId, int actorUserId, string actorRole, UpdateQueueStatusRequest request,
        string? ipAddress, CancellationToken ct)
    {
        var target = (QueueStatus)request.NewStatus;
        var source = target == QueueStatus.InImaging ? QueueStatus.InConsultation : QueueStatus.InImaging;
        var permission = QueueStateMachine.ValidateTransition(source, target, actorRole);
        if (permission.IsFailure) return Result<QueueEntryResponse>.Failure(permission.Error);
        if (actorUserId <= 0 || queueEntryId <= 0 || request.DentistId.HasValue || request.Reason?.Length > 500 ||
            (target == QueueStatus.InImaging && string.IsNullOrWhiteSpace(request.Reason)))
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);
                if (entry.Status != source || entry.QueueDate != _vietnamClock.Today || entry.Visit is null ||
                    entry.Visit.Status != VisitStatuses.InProgress || entry.Visit.IsLocked ||
                    !entry.DentistId.HasValue || entry.Visit.DentistId != entry.DentistId)
                    return Result<QueueEntryResponse>.Failure(Error.QueueInvalidStateTransition);
                if (actorRole == RoleCodes.Dentist && entry.DentistId != actorUserId)
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
                var dentist = await _userRepository.FindByIdAsync(entry.DentistId.Value, transactionCt);
                if (dentist is null || !dentist.IsActive || dentist.Role?.RoleCode != RoleCodes.Dentist)
                    return Result<QueueEntryResponse>.Failure(Error.Validation);
                var now = DateTime.UtcNow;
                entry.Status = target; entry.UpdatedAt = now;
                if (target == QueueStatus.Waiting) entry.IsPriority = true;
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId, FromStatus = source, ToStatus = target,
                    ChangedByUserId = actorUserId, ChangedAt = now,
                    Reason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim()
                }, transactionCt);
                await _unitOfWork.SaveChangesAsync(transactionCt);
                // Clinical indication belongs in protected status history, never in the audit payload.
                await _auditLogger.LogRequiredAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId, actorUserId,
                    JsonSerializer.Serialize(new { action = "ImagingRouting", visitId = entry.VisitId,
                        dentistId = entry.DentistId, fromStatus = (int)source, toStatus = (int)target }), ipAddress, transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }

    public Task<List<UnfinishedDentistVisit>> GetUnfinishedVisitsAsync(int dentistId, CancellationToken ct)
        => _queueRepository.GetUnfinishedVisitsAsync(dentistId, ct);

    public Task<List<OvernightVisit>> GetOvernightVisitsAsync(int dentistId, CancellationToken ct)
        => _queueRepository.GetOvernightVisitsAsync(dentistId, _vietnamClock.Today, ct);

    public async Task<Result<QueueEntryResponse>> ResolveOvernightAsync(int id, int dentistId, bool cancel,
        string? ipAddress, CancellationToken ct)
    {
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async tx =>
            {
                var entry = await _queueRepository.GetByIdAsync(id, tx);
                if (entry?.Visit is null || entry.Visit.DentistId != dentistId || entry.DentistId != dentistId)
                    return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);
                var today = _vietnamClock.Today;
                if (entry.QueueDate >= today || entry.Status != QueueStatus.InConsultation ||
                    entry.Visit.Status != VisitStatuses.InProgress || entry.Visit.IsLocked)
                    return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent);
                if (cancel)
                    return await FinishCoreAsync(id, dentistId, RoleCodes.Dentist,
                        new UpdateQueueStatusRequest((int)QueueStatus.Cancelled, Reason: "Nha sĩ chọn hủy ca khám qua ngày"),
                        ipAddress, tx);

                var previousDate = entry.QueueDate;
                var previousNumber = entry.QueueNumber;
                entry.QueueNumber = await _queueRepository.GetNextQueueNumberAsync(today, tx);
                entry.QueueDate = today;
                entry.UpdatedAt = _vietnamClock.UtcNow;
                await _unitOfWork.SaveChangesAsync(tx);
                await _auditLogger.LogRequiredAsync("OvernightContinueVisit", "QueueEntry", id, dentistId,
                    JsonSerializer.Serialize(new { previousDate, previousNumber, entry.QueueDate, entry.QueueNumber }), ipAddress, tx);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(entry, tx));
            }, ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }
    public async Task<Result<QueueEntryResponse>> UpdateQueueStatusAsync(
        int queueEntryId,
        int actorUserId,
        string actorRole,
        UpdateQueueStatusRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        // Calling must go through the dedicated call-next operation, never the generic status update.
        if (request.NewStatus is (int)QueueStatus.Calling or (int)QueueStatus.Skipped)
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        if (request.NewStatus == (int)QueueStatus.InConsultation)
            return await StartSelectedAsync(queueEntryId, actorUserId, actorRole, request, ipAddress, ct);
        if (request.NewStatus is (int)QueueStatus.InImaging or (int)QueueStatus.Waiting)
            return await RouteImagingAsync(queueEntryId, actorUserId, actorRole, request, ipAddress, ct);
        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(
                transactionCt => FinishCoreAsync(queueEntryId, actorUserId, actorRole, request, ipAddress, transactionCt), ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }
    private async Task<Result<QueueEntryResponse>> FinishCoreAsync(int queueEntryId, int actorUserId, string actorRole,
        UpdateQueueStatusRequest request, string? ipAddress, CancellationToken ct)
    {
        if (queueEntryId <= 0 || actorUserId <= 0 || request.Reason?.Length > 500) return Result<QueueEntryResponse>.Failure(Error.Validation);
        var entry = await _queueRepository.GetByIdAsync(queueEntryId, ct);
        if (entry is null)
            return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);

        var targetStatus = (QueueStatus)request.NewStatus;
        var clinicalCancellation = targetStatus == QueueStatus.Cancelled && entry.Visit?.Status == VisitStatuses.InProgress &&
            entry.Status is (QueueStatus.Waiting or QueueStatus.Calling or QueueStatus.InConsultation or QueueStatus.InImaging or QueueStatus.Paused);
        if (clinicalCancellation)
        {
            if (entry.Visit!.IsLocked) return Result<QueueEntryResponse>.Failure(Error.QueueInvalidStateTransition);
            if (actorRole is not (RoleCodes.Admin or RoleCodes.Dentist)) return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
            if (actorRole == RoleCodes.Dentist && entry.Visit!.DentistId != actorUserId) return Result<QueueEntryResponse>.Failure(Error.Forbidden);
            if (string.IsNullOrWhiteSpace(request.Reason)) return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Vui lòng ghi lý do hủy ca đã bắt đầu khám.");
        }
        else
        {
            var transitionValidation = QueueStateMachine.ValidateTransition(entry.Status, targetStatus, actorRole);
            if (transitionValidation.IsFailure) return Result<QueueEntryResponse>.Failure(transitionValidation.Error);
        }
        if (targetStatus == QueueStatus.Completed && (entry.Visit is null || entry.Visit.Status != VisitStatuses.InProgress || entry.Visit.IsLocked))
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        if (targetStatus == QueueStatus.Completed && actorRole == RoleCodes.Dentist && entry.Visit!.DentistId != actorUserId)
            return Result<QueueEntryResponse>.Failure(Error.Forbidden);
        if (clinicalCancellation)
        {
            var cancellation = await _invoiceDraft.StageVisitCancellationAsync(entry.Visit!, actorUserId, actorRole, ipAddress, ct);
            if (cancellation.IsFailure) return Result<QueueEntryResponse>.Failure(cancellation.Error);
        }
        if (entry.Visit is not null)
        {
            var release = await _visitChairs.ReleaseAsync(entry.Visit, actorUserId, ct);
            if (release.IsFailure) return Result<QueueEntryResponse>.Failure(release.Error);
        }

        if (targetStatus == QueueStatus.Completed)
        {
            entry.Visit!.IsLocked = true;
            entry.Visit.LockedAt = DateTime.UtcNow;
            entry.Visit.LockedBy = actorUserId;
            entry.Visit.Status = VisitStatuses.Completed;
            entry.Visit.EndedAt = DateTime.UtcNow;
            entry.Visit.UpdatedAt = DateTime.UtcNow;
        }
        else if (targetStatus == QueueStatus.Cancelled)
        {
            if (entry.Visit is not null)
            {
                if (clinicalCancellation)
                {
                    entry.Visit.Diagnosis = null;
                    entry.Visit.ClinicalNotes = null;
                }
                entry.Visit.Status = VisitStatuses.Cancelled;
                entry.Visit.EndedAt = DateTime.UtcNow;
                entry.Visit.UpdatedAt = DateTime.UtcNow;
            }
        }

        var history = new QueueStatusHistory
        {
            QueueEntryId = entry.QueueEntryId,
            FromStatus = entry.Status,
            ToStatus = targetStatus,
            ChangedByUserId = actorUserId,
            ChangedAt = DateTime.UtcNow,
            Reason = request.Reason?.Trim()
        };

        entry.Status = targetStatus;
        entry.UpdatedAt = DateTime.UtcNow;

        await _queueRepository.AddStatusHistoryAsync(history, ct);
        if (targetStatus == QueueStatus.Completed)
        {
            var draft = await _invoiceDraft.GenerateAsync(entry.Visit!, actorUserId, actorRole, ipAddress, ct);
            if (draft.IsFailure) return Result<QueueEntryResponse>.Failure(draft.Error);
        }
        else await _unitOfWork.SaveChangesAsync(ct);

        await _auditLogger.LogRequiredAsync(
            action: AuditActions.QueueStatusChanged,
            entityType: "QueueEntry",
            entityId: entry.QueueEntryId,
            userId: actorUserId,
            detail: JsonSerializer.Serialize(new
            {
                visitId = entry.VisitId, roomId = entry.Visit?.RoomId, fromStatus = (int?)history.FromStatus, toStatus = (int)targetStatus,
                changedFields = new[]
                {
                    nameof(QueueEntry.Status),
                    nameof(QueueEntry.IsPriority),
                    nameof(QueueEntry.DentistId),
                    nameof(QueueEntry.UpdatedAt)
                }
            }),
            ipAddress: ipAddress,
            ct: ct);

        return Result<QueueEntryResponse>.Success(await ToResponseAsync(entry, ct));
    }

    public async Task<Result<PagedResult<QueueEntryResponse>>> GetTodayQueueAsync(
        QueueQueryRequest request,
        CancellationToken ct = default)
    {
        var targetDate = request.Date ?? _vietnamClock.Today;
        QueueStatus? status = request.Status.HasValue ? (QueueStatus)request.Status.Value : null;

        var (items, totalCount) = await _queueRepository.GetTodayQueueAsync(
            targetDate,
            status,
            request.DentistId,
            request.Page,
            request.PageSize,
            ct);

        var locations = await LocationsAsync(items.Select(q => q.DentistId), ct);
        var responseItems = await ToResponsesAsync(items, locations, ct);
        var page = PagedResult<QueueEntryResponse>.Create(
            responseItems,
            totalCount,
            request.Page,
            request.PageSize);

        return Result<PagedResult<QueueEntryResponse>>.Success(page);
    }

    public async Task<Result<QueueEntryDetailResponse>> GetQueueEntryDetailAsync(
        int queueEntryId,
        CancellationToken ct = default)
    {
        var entry = await _queueRepository.GetByIdAsync(queueEntryId, ct);
        if (entry is null)
            return Result<QueueEntryDetailResponse>.Failure(Error.QueueEntryNotFound);

        var histories = await _queueRepository.GetStatusHistoriesAsync(queueEntryId, ct);
        var detail = new QueueEntryDetailResponse(
            await ToResponseAsync(entry, ct),
            histories.Select(ToHistoryResponse).ToList());

        return Result<QueueEntryDetailResponse>.Success(detail);
    }

    public async Task<Result<IReadOnlyList<CallingDentistResponse>>> GetCallingDentistsAsync(string? actorRole, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Dentist or RoleCodes.Assistant or RoleCodes.Receptionist))
            return Result<IReadOnlyList<CallingDentistResponse>>.Failure(Error.Forbidden);
        var dentists = await _userRepository.GetActiveDentistsAsync(ct);
        var locations = await LocationsAsync(dentists.Select(d => (int?)d.UserId), ct);
        return Result<IReadOnlyList<CallingDentistResponse>>.Success(dentists.Select(d =>
        {
            locations.TryGetValue(d.UserId, out var location);
            return new CallingDentistResponse(d.UserId, d.FullName, location?.ChairNumber, location?.RoomName);
        }).ToArray());
    }

    public async Task<Result<QueueEntryResponse>> TransferDentistAsync(
        int queueEntryId, int actorUserId, string actorRole, TransferDentistRequest request,
        string? ipAddress, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Admin or RoleCodes.Receptionist or RoleCodes.Dentist))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || actorUserId <= 0 || request.TargetDentistId <= 0 || request.ExpectedDentistId <= 0 ||
            request.ExpectedStatus is not (1 or 2 or 5 or 6) || request.TargetDentistId == request.ExpectedDentistId ||
            !request.Confirmed || request.Reason?.Length > 500)
            return Result<QueueEntryResponse>.Failure(Error.Validation);

        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null) return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);
                var visit = entry.Visit;
                if (visit is null || entry.QueueDate != _vietnamClock.Today || visit.IsLocked ||
                    entry.DentistId != request.ExpectedDentistId || (int)entry.Status != request.ExpectedStatus ||
                    entry.DentistId == request.TargetDentistId)
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransferBlocked);

                var unstartedWaiting = entry.Status == QueueStatus.Waiting &&
                    visit.Status == VisitStatuses.Created && !visit.StartedAt.HasValue && !visit.RoomId.HasValue &&
                    (!visit.DentistId.HasValue || visit.DentistId == entry.DentistId);
                var activeVisit = visit.Status == VisitStatuses.InProgress && visit.StartedAt.HasValue &&
                    visit.DentistId == entry.DentistId && entry.Status is
                        (QueueStatus.Waiting or QueueStatus.Calling or QueueStatus.InConsultation or QueueStatus.InImaging);
                if (!unstartedWaiting && !activeVisit)
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransferBlocked);

                var actor = await _userRepository.FindByIdAsync(actorUserId, transactionCt);
                if (actor is not { IsActive: true } || actor.Role?.RoleCode != actorRole ||
                    (actorRole == RoleCodes.Dentist && entry.DentistId != actorUserId))
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);

                var target = await _userRepository.FindByIdAsync(request.TargetDentistId, transactionCt);
                if (target is not { IsActive: true } || target.Role?.RoleCode != RoleCodes.Dentist)
                    return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Nha sĩ tiếp nhận không hợp lệ hoặc không hoạt động.");

                var sourceDentistId = entry.DentistId.Value;
                var sourceRoomId = visit.RoomId;
                if (activeVisit)
                {
                    var chairTransfer = await _visitChairs.TransferAsync(visit, request.TargetDentistId, actorUserId, transactionCt);
                    if (chairTransfer.IsFailure)
                        return Result<QueueEntryResponse>.Failure(chairTransfer.Error);
                }

                var now = _vietnamClock.UtcNow;
                entry.DentistId = request.TargetDentistId;
                entry.Dentist = target;
                entry.UpdatedAt = now;
                visit.DentistId = request.TargetDentistId;
                visit.Dentist = target;
                visit.UpdatedAt = now;
                var reason = string.IsNullOrWhiteSpace(request.Reason) ? "Chuyển bác sĩ" : request.Reason.Trim();
                await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
                {
                    QueueEntryId = entry.QueueEntryId,
                    FromStatus = entry.Status,
                    ToStatus = entry.Status,
                    ChangedByUserId = actorUserId,
                    ChangedAt = now,
                    Reason = reason
                }, transactionCt);
                await _unitOfWork.SaveChangesAsync(transactionCt);
                await _auditLogger.LogRequiredAsync(AuditActions.QueueStatusChanged, "QueueEntry", entry.QueueEntryId,
                    actorUserId, JsonSerializer.Serialize(new
                    {
                        action = "TransferDentist",
                        visitId = entry.VisitId,
                        fromDentistId = sourceDentistId,
                        toDentistId = request.TargetDentistId,
                        fromRoomId = sourceRoomId,
                        toRoomId = visit.RoomId,
                        status = (int)entry.Status,
                        reason
                    }), ipAddress, transactionCt);

                var refreshed = await _queueRepository.GetByIdAsync(entry.QueueEntryId, transactionCt);
                return Result<QueueEntryResponse>.Success(await ToResponseAsync(refreshed ?? entry, transactionCt));
            }, ct);
        }
        catch (ConcurrentOperationException)
        {
            return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent);
        }
    }

    public async Task<Result<QueueEntryResponse>> CallNextAsync(
        int actorUserId,
        string actorRole,
        CallNextRequest request,
        string? ipAddress,
        CancellationToken ct = default)
    {
        // DL-258: invitation is distinct from starting a clinical Visit.
        if (actorRole is not (RoleCodes.Dentist or RoleCodes.Admin or RoleCodes.Assistant))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (actorUserId <= 0 || request.DentistId is <= 0)
            return Result<QueueEntryResponse>.Failure(Error.Validation);
        if (actorRole == RoleCodes.Dentist && request.DentistId.HasValue && request.DentistId != actorUserId)
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);

        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(
                transactionCt => CallNextCoreAsync(actorUserId, actorRole, request, ipAddress, transactionCt), ct);
        }
        catch (ConcurrentOperationException) { return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent); }
    }

    private async Task<Result<QueueEntryResponse>> CallNextCoreAsync(
        int actorUserId, string actorRole, CallNextRequest request, string? ipAddress, CancellationToken ct)
    {
        int targetDentistId;
        if (actorRole == RoleCodes.Dentist)
        {
            targetDentistId = actorUserId;
            var actor = await _userRepository.FindByIdAsync(actorUserId, ct);
            if (actor is null || !actor.IsActive || actor.Role?.RoleCode != RoleCodes.Dentist)
                return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        }
        else
        {
            if (!request.DentistId.HasValue)
                return Result<QueueEntryResponse>.Failure(Error.QueueDentistRequired);

            var dentist = await _userRepository.FindByIdAsync(request.DentistId.Value, ct);
            if (dentist is null || !dentist.IsActive || dentist.Role?.RoleCode != RoleCodes.Dentist)
                return Result<QueueEntryResponse>.Failure(Error.Validation.Code, "Nha sĩ được chỉ định không hợp lệ hoặc không hoạt động.");

            targetDentistId = request.DentistId.Value;
            if (actorRole == RoleCodes.Assistant && !await IsSupportingDentistAsync(actorUserId, targetDentistId, ct))
                return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        }

        return await InviteNextWaitingAsync(actorUserId, actorRole, targetDentistId, ipAddress, ct);
    }

    private async Task<Result<QueueEntryResponse>> InviteNextWaitingAsync(
        int actorUserId, string actorRole, int targetDentistId, string? ipAddress, CancellationToken ct, QueueEntry? selectedEntry = null)
    {
        var today = _vietnamClock.Today;
        var nextEntry = selectedEntry ?? await _queueRepository.GetNextWaitingEntryAsync(today, targetDentistId, ct, assignedOnly: actorRole == RoleCodes.Assistant);
        // Returning from imaging resumes the same Visit; only a different active Visit blocks the dentist.
        if (await _visitRepository.HasActiveVisitForDentistAsync(targetDentistId, ct, nextEntry?.VisitId ?? nextEntry?.Visit?.VisitId))
            return Result<QueueEntryResponse>.Failure(Error.DentistHasActiveVisit);
        if (nextEntry is null)
            return Result<QueueEntryResponse>.Failure(Error.QueueNoWaitingPatients);

        if (nextEntry.Status != QueueStatus.Waiting || nextEntry.QueueDate != today || nextEntry.Visit is null ||
            nextEntry.Visit.IsLocked || nextEntry.Visit.Status is not (VisitStatuses.Created or VisitStatuses.InProgress) ||
            (nextEntry.DentistId.HasValue && nextEntry.DentistId != targetDentistId) ||
            (nextEntry.Visit.DentistId.HasValue && nextEntry.Visit.DentistId != targetDentistId))
            return Result<QueueEntryResponse>.Failure(Error.QueueInvalidStateTransition);
        if (actorRole == RoleCodes.Assistant && nextEntry.DentistId != targetDentistId)
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);

        var chairReady = await _visitChairs.CheckReadyAsync(nextEntry.Visit!, targetDentistId, ct);
        if (chairReady.IsFailure) return Result<QueueEntryResponse>.Failure(chairReady.Error);
        nextEntry.Status = QueueStatus.Calling;
        nextEntry.DentistId = targetDentistId;
        return await RecordInvitationAsync(nextEntry, QueueStatus.Waiting, actorUserId,
            actorRole is RoleCodes.Dentist or RoleCodes.Assistant, ipAddress, ct);
    }

    public async Task<Result<QueueEntryResponse>> CallOnTvAsync(
        int queueEntryId, int actorUserId, string actorRole, string? ipAddress, CancellationToken ct = default)
    {
        if (actorRole is not (RoleCodes.Dentist or RoleCodes.Assistant))
            return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
        if (queueEntryId <= 0 || actorUserId <= 0)
            return Result<QueueEntryResponse>.Failure(Error.Validation);

        try
        {
            return await _unitOfWork.ExecuteSerializableTransactionAsync(async transactionCt =>
            {
                var actor = await _userRepository.FindByIdAsync(actorUserId, transactionCt);
                if (actor is not { IsActive: true } || actor.Role?.RoleCode != actorRole)
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);

                var entry = await _queueRepository.GetByIdAsync(queueEntryId, transactionCt);
                if (entry is null)
                    return Result<QueueEntryResponse>.Failure(Error.QueueEntryNotFound);

                if (actorRole == RoleCodes.Dentist && entry.Status == QueueStatus.Waiting)
                {
                    if (entry.DentistId.HasValue && entry.DentistId != actorUserId)
                        return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);
                    if (entry.QueueDate != _vietnamClock.Today)
                        return Result<QueueEntryResponse>.Failure(Error.QueueTvCallBlocked);
                    return await InviteNextWaitingAsync(actorUserId, actorRole, actorUserId, ipAddress, transactionCt, entry);
                }

                if (entry.DentistId is not { } dentistId ||
                    (actorRole == RoleCodes.Dentist && dentistId != actorUserId) ||
                    (actorRole == RoleCodes.Assistant && !await IsSupportingDentistAsync(actorUserId, dentistId, transactionCt)))
                    return Result<QueueEntryResponse>.Failure(Error.QueueTransitionForbidden);

                var visit = entry.Visit;
                if (entry.QueueDate != _vietnamClock.Today || entry.Status != QueueStatus.Calling ||
                    visit is not { IsLocked: false, Status: VisitStatuses.Created or VisitStatuses.InProgress } ||
                    (visit.DentistId.HasValue && visit.DentistId != dentistId))
                    return Result<QueueEntryResponse>.Failure(Error.QueueTvCallBlocked);

                var chairReady = await _visitChairs.CheckReadyAsync(visit, dentistId, transactionCt);
                if (chairReady.IsFailure)
                    return Result<QueueEntryResponse>.Failure(chairReady.Error);

                // Nhấp lại từ hai thiết bị không phát trùng hoặc gia hạn lời mời đang chạy.
                var now = _vietnamClock.UtcNow;
                if (entry.PublicCalledAtUtc is DateTime calledAt && calledAt <= now && calledAt + PublicCallLifetime > now)
                {
                    var activeCalls = await _queueRepository.GetActivePublicCallsAsync(
                        entry.QueueDate, now - PublicCallLifetime, now, transactionCt);
                    if (activeCalls.Any(call => call.QueueEntryId == entry.QueueEntryId))
                        return Result<QueueEntryResponse>.Success(await ToResponseAsync(entry, transactionCt));
                }

                return await RecordInvitationAsync(entry, QueueStatus.Calling, actorUserId, true, ipAddress, transactionCt);
            }, ct);
        }
        catch (ConcurrentOperationException)
        {
            return Result<QueueEntryResponse>.Failure(Error.QueueConcurrent);
        }
    }

    private async Task<Result<QueueEntryResponse>> RecordInvitationAsync(
        QueueEntry entry, QueueStatus fromStatus, int actorUserId, bool publishesOnTv, string? ipAddress, CancellationToken ct)
    {
        var now = _vietnamClock.UtcNow;
        entry.UpdatedAt = now;
        await _queueRepository.AddStatusHistoryAsync(new QueueStatusHistory
        {
            QueueEntryId = entry.QueueEntryId,
            FromStatus = fromStatus,
            ToStatus = QueueStatus.Calling,
            ChangedByUserId = actorUserId,
            ChangedAt = now,
            Reason = publishesOnTv ? QueueStatusHistory.PublicInvitationReason : "Mời vào phòng (Calling - DL-258)"
        }, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditLogger.LogRequiredAsync(
            action: AuditActions.QueueStatusChanged,
            entityType: "QueueEntry",
            entityId: entry.QueueEntryId,
            userId: actorUserId,
            detail: JsonSerializer.Serialize(new
            {
                action = fromStatus == QueueStatus.Calling ? "CallOnTv" : "CallNext",
                queueEntryId = entry.QueueEntryId,
                dentistId = entry.DentistId,
                queueNumber = entry.QueueNumber,
                publishesOnTv,
                fromStatus = (int)fromStatus,
                toStatus = (int)QueueStatus.Calling
            }),
            ipAddress: ipAddress,
            ct: ct);

        var refreshed = await _queueRepository.GetByIdAsync(entry.QueueEntryId, ct);
        return Result<QueueEntryResponse>.Success(await ToResponseAsync(refreshed ?? entry, ct));
    }

    private async Task<Dictionary<int, QueueDentistLocation>> LocationsAsync(IEnumerable<int?> dentistIds, CancellationToken ct)
    {
        var ids = dentistIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToArray();
        if (ids.Length == 0) return [];
        var locations = await _queueRepository.GetDentistLocationsAsync(ids, ct);
        return locations.ToDictionary(location => location.DentistId);
    }

    private static QueueDentistLocation? LocationFor(QueueEntry entry, IReadOnlyDictionary<int, QueueDentistLocation> locations)
        => entry.Status != QueueStatus.Paused && entry.DentistId is int id && locations.TryGetValue(id, out var location) ? location : null;

    private async Task<List<QueueEntryResponse>> ToResponsesAsync(
        IReadOnlyCollection<QueueEntry> entries,
        IReadOnlyDictionary<int, QueueDentistLocation> locations,
        CancellationToken ct)
    {
        if (entries.Count == 0)
            return [];

        var today = _vietnamClock.Today;
        var childPatientIds = entries
            .Where(q => q.Patient is not null && PatientAccountAge.IsUnderMinimumAge(q.Patient.DateOfBirth, today))
            .Select(q => q.PatientId)
            .Distinct()
            .ToArray();

        IReadOnlySet<int> activeGuardianWardIds = childPatientIds.Length > 0 && _guardianRepository is not null
            ? await _guardianRepository.GetWardPatientIdsWithActiveGuardianAsync(childPatientIds, ct) ?? new HashSet<int>()
            : new HashSet<int>();

        return entries
            .Select(q => ToResponse(q, LocationFor(q, locations), activeGuardianWardIds, today))
            .ToList();
    }

    private async Task<QueueEntryResponse> ToResponseAsync(QueueEntry entry, CancellationToken ct)
    {
        var locations = await LocationsAsync([entry.DentistId], ct);
        return (await ToResponsesAsync([entry], locations, ct))[0];
    }

    private static QueueEntryResponse ToResponse(
        QueueEntry q,
        QueueDentistLocation? location,
        IReadOnlySet<int> activeGuardianWardIds,
        DateOnly today)
    {
        DateOnly? patientDob = q.Patient?.DateOfBirth;
        var isChild = patientDob.HasValue && PatientAccountAge.IsUnderMinimumAge(patientDob.Value, today);
        var missingGuardianAccount = isChild && !activeGuardianWardIds.Contains(q.PatientId);
        return new(
            q.QueueEntryId,
            q.PatientId,
            q.Patient?.PatientCode ?? string.Empty,
            q.Patient?.FullName ?? string.Empty,
            q.Patient?.Phone ?? string.Empty,
            q.AppointmentId,
            q.DentistId,
            q.Dentist?.FullName,
            q.VisitId,
            q.QueueDate,
            q.QueueNumber,
            q.IsPriority,
            q.CheckInTime,
            (int)q.Status,
            QueueStatusDescriptions.GetDescription(q.Status),
            q.Notes,
            q.CreatedAt,
            q.Status == QueueStatus.Calling && q.Visit is { Status: VisitStatuses.Created, IsLocked: false, StartedAt: null },
            location?.ChairNumber,
            location?.RoomName,
            q.Visit is { Status: VisitStatuses.InProgress, IsLocked: false } &&
                q.Status is (QueueStatus.Waiting or QueueStatus.Calling or QueueStatus.InConsultation or QueueStatus.InImaging or QueueStatus.Paused),
            q.Appointment?.IsEmergency ?? false,
            PatientDateOfBirth: patientDob,
            IsChildPatient: isChild,
            MissingGuardianAccount: missingGuardianAccount,
            TvCallExpiresAtUtc: q.Status == QueueStatus.Calling && q.QueueDate == today
                ? q.PublicCalledAtUtc + PublicCallLifetime
                : null
        );
    }

    private static QueueStatusHistoryResponse ToHistoryResponse(QueueStatusHistory h)
        => new(
            h.QueueStatusHistoryId,
            h.QueueEntryId,
            (int?)h.FromStatus,
            h.FromStatus.HasValue ? QueueStatusDescriptions.GetDescription(h.FromStatus.Value) : null,
            (int)h.ToStatus,
            QueueStatusDescriptions.GetDescription(h.ToStatus),
            h.ChangedByUserId,
            h.ChangedByUser?.FullName ?? (h.ChangedByUserId is null ? "Hệ thống" : string.Empty),
            h.ChangedAt,
            h.Reason
        );

    public async Task<Result<PublicQueueMonitorResponse>> GetPublicQueueDisplayAsync(CancellationToken ct = default)
    {
        var now = _vietnamClock.UtcNow;
        var today = DateOnly.FromDateTime(_vietnamClock.ToVietnamTime(now));
        var calls = await _queueRepository.GetActivePublicCallsAsync(today, now - PublicCallLifetime, now, ct);
        var locations = await LocationsAsync(calls.Select(call => call.QueueEntry.DentistId), ct);
        var responseTime = _vietnamClock.UtcNow;
        var activeCalls = calls
            .Where(call => call.ChangedAt + PublicCallLifetime > responseTime)
            .Select(call => ToPublicResponse(call, LocationFor(call.QueueEntry, locations)))
            .ToList();

        return Result<PublicQueueMonitorResponse>.Success(new PublicQueueMonitorResponse(activeCalls, []));
    }

    public static string MaskPatientName(string? fullName)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return "Bệnh nhân";

        var normalized = string.Join(" ", fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (normalized.EndsWith(" (DEMO)", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[..^" (DEMO)".Length].Trim();
        }

        return string.IsNullOrWhiteSpace(normalized) ? "Bệnh nhân" : normalized;
    }

    public static string FormatQueueNumber(int queueNumber, bool isPriority)
    {
        var prefix = isPriority ? "A" : "A";
        return $"{prefix}-{queueNumber:D3}";
    }

    private static PublicQueueItemResponse ToPublicResponse(QueueStatusHistory call, QueueDentistLocation? location)
        => new(
            FormatQueueNumber(call.QueueEntry.QueueNumber, call.QueueEntry.IsPriority),
            MaskPatientName(call.QueueEntry.Patient?.FullName),
            (int)call.ToStatus,
            call.ChangedAt + PublicCallLifetime,
            location?.RoomName
        );

}
