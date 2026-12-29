using Dental.Application.Common;
using Dental.Application.Interfaces;
using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Dental.Infrastructure.Data.Seeders;

/// <summary>
/// Seed kịch bản lâm sàng mẫu (Development only).
/// </summary>
public static partial class ClinicalDemoDataSeeder
{
    public static async Task SeedAsync(DentalDbContext db, ILogger logger, IKeyedIdentityHasher identityHasher,
        CancellationToken ct = default)
    {
        if (await db.Patients.AnyAsync(ct))
        {
            await EnsurePrimaryDemoPatientIdentityAsync(db, logger, identityHasher, ct);
            await SettleLegacyDemoPartialInvoicesAsync(db, logger, ct);
            await NormalizeLegacyPausedQueueEntriesAsync(db, logger, ct);
            return;
        }

        var users = await db.Users.ToDictionaryAsync(u => u.Phone, u => u, ct);
        if (!users.TryGetValue("0900000002", out var receptionist1) ||
            !users.TryGetValue("0900000003", out var dentist1) ||
            !users.TryGetValue("0900000004", out var assistant1) ||
            !users.TryGetValue("0900000005", out var patientUser1))
        {
            logger.LogWarning("ClinicalDemoDataSeeder: Thiếu các tài khoản demo cơ bản, bỏ qua seed lâm sàng.");
            return;
        }

        var dentist2 = users.GetValueOrDefault("0900000013") ?? dentist1;
        var assistant2 = users.GetValueOrDefault("0900000014") ?? assistant1;
        var patientUser2 = users.GetValueOrDefault("0900000021");
        var patientUser3 = users.GetValueOrDefault("0900000023");
        var adminUser = await db.Users.FirstOrDefaultAsync(u => u.Role.RoleCode == RoleCodes.Admin, ct);
        var adminId = adminUser?.UserId ?? dentist1.UserId;

        var now = DateTime.UtcNow;
        var today = DateOnly.FromDateTime(new VietnamClock(TimeProvider.System).ToVietnamTime(now));

        // 1. Phân công ghế và phòng khám (MOD_MST / MOD_ASS)
        await SeedWorkspacesAsync(db, dentist1, dentist2, assistant1, assistant2, adminId, now, ct);

        // 2. Hồ sơ bệnh nhân & quan hệ giám hộ (MOD_PAT)
        var (p1, p2, p3, p4, p5) = await SeedPatientsAsync(db, patientUser1, patientUser2, patientUser3,
            receptionist1, identityHasher, now, ct);

        // 3. Yêu cầu đặt lịch trực tuyến, Lịch hẹn, Hàng đợi tiếp đón, Ca khám (MOD_APP / MOD_CHK)
        var (appt1, appt2, v1, v2, v3, v4) = await SeedVisitsAndQueueAsync(db, p1, p2, p3, p4, p5, dentist1, dentist2, receptionist1, today, now, ct);

        // 4. Nghiệp vụ chuyên môn, Dược, Tài chính & Kho (MOD_FDI / MOD_RX / MOD_BIL / MOD_INV)
        await SeedClinicalAndInventoryAsync(db, p1, p2, p4, v1, v2, v3, v4, dentist1, dentist2, receptionist1, assistant1, adminId, today, now, ct);

        logger.LogInformation("ClinicalDemoDataSeeder: Hoàn tất seed dữ liệu lâm sàng và vận hành demo.");
    }

    private static async Task EnsurePrimaryDemoPatientIdentityAsync(
        DentalDbContext db, ILogger logger, IKeyedIdentityHasher identityHasher, CancellationToken ct)
    {
        const string demoPhone = "0900000005";
        const string demoCccd = "074088001234";
        var demoUser = await db.Users.Include(u => u.Role)
            .FirstOrDefaultAsync(u => u.Phone == demoPhone, ct);
        if (demoUser is null || demoUser.Role.RoleCode != RoleCodes.Patient) return;

        var expectedHash = identityHasher.Hash(demoCccd);
        var expectedMasked = identityHasher.Mask(demoCccd);
        var patient = await db.Patients
            .FirstOrDefaultAsync(p => p.UserId == demoUser.UserId || p.CitizenIdHash == expectedHash, ct);

        if (patient is null)
        {
            db.Patients.Add(new Patient
            {
                FullName = "Nguyễn Văn An",
                DateOfBirth = new DateOnly(1988, 5, 12),
                Gender = "Nam",
                Phone = demoPhone,
                Email = "nguyenvanan@demo.vn",
                Address = "45 Lê Lợi, TP. Thủ Dầu Một, Bình Dương",
                CitizenIdHash = expectedHash,
                CitizenIdMasked = expectedMasked,
                DocumentType = IdentityDocumentType.CitizenId,
                HashScheme = IdentityHashScheme.HmacCanonical,
                IdentityKeyVersion = identityHasher.CurrentVersion,
                CitizenIdVersion = 1,
                UserId = demoUser.UserId,
                IsActive = true,
                CreatedAt = DateTime.UtcNow,
            });
            if (!demoUser.IsActive) demoUser.IsActive = true;
            await db.SaveChangesAsync(ct);
            logger.LogInformation("ClinicalDemoDataSeeder: Đã bổ sung hồ sơ bệnh nhân demo {Phone}.", demoPhone);
            return;
        }

        var changed = false;
        if (patient.UserId != demoUser.UserId) { patient.UserId = demoUser.UserId; changed = true; }
        if (!patient.IsActive) { patient.IsActive = true; changed = true; }
        if (patient.Phone != demoPhone) { patient.Phone = demoPhone; changed = true; }
        if (patient.DateOfBirth == default) { patient.DateOfBirth = new DateOnly(1988, 5, 12); changed = true; }
        if (patient.CitizenIdHash != expectedHash) { patient.CitizenIdHash = expectedHash; changed = true; }
        if (patient.CitizenIdMasked != expectedMasked) { patient.CitizenIdMasked = expectedMasked; changed = true; }
        if (patient.DocumentType != IdentityDocumentType.CitizenId) { patient.DocumentType = IdentityDocumentType.CitizenId; changed = true; }
        if (patient.HashScheme != IdentityHashScheme.HmacCanonical) { patient.HashScheme = IdentityHashScheme.HmacCanonical; changed = true; }
        if (patient.IdentityKeyVersion != identityHasher.CurrentVersion) { patient.IdentityKeyVersion = identityHasher.CurrentVersion; changed = true; }
        if (!demoUser.IsActive) { demoUser.IsActive = true; changed = true; }

        if (changed)
        {
            patient.UpdatedAt = DateTime.UtcNow;
            await db.SaveChangesAsync(ct);
            logger.LogInformation("ClinicalDemoDataSeeder: Đã đồng bộ định danh bệnh nhân demo {Phone}.", demoPhone);
        }
    }

    public static string BuildLegacySettlementReference(int invoiceId) => $"STL-INV-{invoiceId}";

    private static async Task SettleLegacyDemoPartialInvoicesAsync(
        DentalDbContext db, ILogger logger, CancellationToken ct)
    {
        var partialInvoices = await db.Invoices
            .Where(i => i.Status == InvoiceStatus.PartiallyPaid && i.InvoiceCode.StartsWith("HD-"))
            .ToListAsync(ct);
        if (partialInvoices.Count == 0) return;

        var now = DateTime.UtcNow;
        foreach (var invoice in partialInvoices)
        {
            var remaining = invoice.FinalAmount - invoice.PaidAmount;
            if (remaining > 0)
            {
                db.PaymentTransactions.Add(new PaymentTransaction
                {
                    InvoiceId = invoice.Id,
                    Amount = remaining,
                    AmountTendered = remaining,
                    ChangeAmount = 0m,
                    PaymentMethod = "BankTransfer",
                    TransactionReference = BuildLegacySettlementReference(invoice.Id),
                    Source = "ManualConfirm",
                    BankReceivedAmount = remaining,
                    CashierId = invoice.CreatedByUserId,
                    PaidAt = now,
                    RequestId = Guid.NewGuid(),
                    TransactionType = "Receipt",
                    PrintCount = 0,
                    Note = "Tất toán hóa đơn mẫu sau khi bỏ chế độ ghi nợ",
                });
            }
            invoice.PaidAmount = invoice.FinalAmount;
            invoice.Status = InvoiceStatus.Paid;
        }
        await db.SaveChangesAsync(ct);
        logger.LogInformation("ClinicalDemoDataSeeder: Đã tất toán {Count} hóa đơn demo thanh toán một phần cũ.", partialInvoices.Count);
    }

    private static async Task NormalizeLegacyPausedQueueEntriesAsync(
        DentalDbContext db, ILogger logger, CancellationToken ct)
    {
        var pausedEntries = await db.QueueEntries
            .Include(q => q.Visit)
            .Where(q => q.Status == QueueStatus.Paused)
            .ToListAsync(ct);
        if (pausedEntries.Count == 0) return;

        var now = DateTime.UtcNow;
        var updated = 0;
        foreach (var entry in pausedEntries)
        {
            if (entry.Visit is { IsLocked: true }) continue;
            entry.Status = QueueStatus.Waiting;
            entry.DentistId = null;
            entry.PublicCalledAtUtc = null;
            entry.PublicCalledByUserId = null;
            entry.UpdatedAt = now;
            if (entry.Visit is not null)
            {
                entry.Visit.Status = VisitStatuses.Created;
                entry.Visit.DentistId = null;
                entry.Visit.RoomId = null;
                entry.Visit.StartedAt = null;
                entry.Visit.EndedAt = null;
                entry.Visit.Diagnosis = null;
                entry.Visit.ClinicalNotes = null;
                entry.Visit.UpdatedAt = now;
            }
            entry.AppendStatusHistory(new QueueStatusHistory
            {
                QueueEntryId = entry.QueueEntryId,
                FromStatus = QueueStatus.Paused,
                ToStatus = QueueStatus.Waiting,
                ChangedByUserId = null,
                ChangedAt = now,
                Reason = "Chuyển lượt tạm dừng cũ về hàng chờ chung sau khi bỏ tính năng tạm dừng ca"
            });
            updated++;
        }
        if (updated == 0) return;
        await db.SaveChangesAsync(ct);
        logger.LogInformation("ClinicalDemoDataSeeder: Đã chuyển {Count} lượt hàng đợi tạm dừng cũ về trạng thái Đang chờ.", updated);
    }
}
