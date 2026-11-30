using Dental.Domain.Constants;
using Dental.Domain.Entities;
using Dental.Infrastructure.Data;
using Dental.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Dental.Infrastructure.Data.Seeders;

/// <summary>
/// Seed dữ liệu khởi tạo: vai trò + tài khoản Admin + danh mục chuẩn (ghế, dịch vụ, vật tư, mẫu giảm giá, cấu hình).
/// Development only: thêm tài khoản demo và kịch bản vận hành lâm sàng nếu Seed:DemoUsers = true.
/// </summary>
public static class DatabaseSeeder
{
    private static readonly (string Code, string Name, string Desc)[] RoleDefs =
    [
        (RoleCodes.Admin,        "Quản trị viên", "Toàn quyền quản trị hệ thống"),
        (RoleCodes.Receptionist, "Lễ tân/Thu ngân", "Quản lý lịch hẹn và thanh toán"),
        (RoleCodes.Dentist,      "Nha sĩ",        "Khám và điều trị"),
        (RoleCodes.Assistant,    "Phụ tá",         "Hỗ trợ khám, quản lý kho"),
        (RoleCodes.Patient,      "Bệnh nhân",      "Đặt lịch, xem hồ sơ cá nhân"),
    ];

    public static async Task SeedAsync(
        DentalDbContext db,
        IConfiguration config,
        ILogger logger,
        bool isDevelopment)
    {
        // 1. Danh mục hệ thống độc lập
        await DentalDiagnosesSeeder.SeedAsync(db);
        await MedicinesSeeder.SeedAsync(db);
        await SystemConfigsSeeder.SeedAsync(db);
        await DiscountPresetsSeeder.SeedAsync(db);

        // 2. Vai trò người dùng
        foreach (var (code, name, desc) in RoleDefs)
        {
            if (!await db.Roles.AnyAsync(r => r.RoleCode == code))
            {
                db.Roles.Add(new Role { RoleCode = code, RoleName = name, Description = desc });
                logger.LogInformation("Seed: thêm vai trò {Code}", code);
            }
        }
        await db.SaveChangesAsync();

        var roleMap = await db.Roles.ToDictionaryAsync(r => r.RoleCode, r => r.RoleId);

        // 3. Tài khoản Admin khởi tạo (bắt buộc)
        var adminPhone    = config["Seed:AdminPhone"];
        var adminPassword = config["Seed:AdminPassword"];
        var demoEnabled = isDevelopment && config.GetValue<bool>("Seed:DemoUsers");
        if (demoEnabled)
        {
            if (string.IsNullOrWhiteSpace(adminPhone)) adminPhone = "0900000001";
            if (adminPhone == "0900000001" && string.IsNullOrWhiteSpace(adminPassword))
                adminPassword = "AdminPassword@123";
        }

        if (string.IsNullOrWhiteSpace(adminPhone) || string.IsNullOrWhiteSpace(adminPassword))
        {
            logger.LogWarning("Seed: thiếu Seed:AdminPhone hoặc Seed:AdminPassword — bỏ qua tạo Admin.");
        }
        else if (!await db.Users.AnyAsync(u => u.Phone == adminPhone))
        {
            var hash = BCrypt.Net.BCrypt.HashPassword(adminPassword, 12);
            db.Users.Add(new User
            {
                Phone                   = adminPhone,
                PasswordHash            = hash,
                FullName                = "Quản trị viên",
                RoleId                  = roleMap[RoleCodes.Admin],
                IsActive                = true,
                RequiresPhoneActivation = false,
                PhoneVerifiedAtUtc      = DateTime.UtcNow,
                CreatedAt               = DateTime.UtcNow,
            });
            logger.LogInformation("Seed: tạo tài khoản Admin (SĐT che: {Masked})", MaskPhone(adminPhone));
            await db.SaveChangesAsync();
        }

        // 4. Danh mục phụ thuộc tài khoản Admin (CreatedByUserId)
        await DentalChairsSeeder.SeedAsync(db);
        await DentalServicesSeeder.SeedAsync(db);
        await MedicalSuppliesSeeder.SeedAsync(db);

        // 5. Tài khoản demo & kịch bản lâm sàng (Development only)
        if (!demoEnabled) return;

        var demoPassword = config["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(demoPassword)) demoPassword = "DemoPassword@123";
        var identityHasher = new KeyedIdentityHasher(config);
        var demoHash = BCrypt.Net.BCrypt.HashPassword(demoPassword, 12);

        (string Phone, string Name, string Role, string? AcademicTitle)[] demos =
        [
            ("0900000002", "Lễ tân Demo",             RoleCodes.Receptionist, null),
            ("0900000012", "Lễ tân Mai Trang",        RoleCodes.Receptionist, null),
            ("0900000003", "Nha sĩ Demo",             RoleCodes.Dentist,      "BS. CKI"),
            ("0900000013", "BS. CKI Lê Hoàng Gia",   RoleCodes.Dentist,      "BS. CKI"),
            ("0900000004", "Phụ tá Demo",             RoleCodes.Assistant,    null),
            ("0900000014", "Phụ tá Thu Hà",           RoleCodes.Assistant,    null),
            ("0900000005", "Nguyễn Văn An",          RoleCodes.Patient,      null),
            ("0900000021", "Trần Thị Bích",          RoleCodes.Patient,      null),
            ("0900000023", "Phạm Đức Huy",           RoleCodes.Patient,      null),
        ];

        foreach (var (phone, name, roleCode, title) in demos)
        {
            if (!await db.Users.AnyAsync(u => u.Phone == phone))
            {
                db.Users.Add(new User
                {
                    Phone                   = phone,
                    PasswordHash            = demoHash,
                    FullName                = name,
                    AcademicTitle           = title,
                    RoleId                  = roleMap[roleCode],
                    IsActive                = true,
                    RequiresPhoneActivation = false,
                    LoginByCitizenId        = roleCode == RoleCodes.Patient,
                    PhoneVerifiedAtUtc      = DateTime.UtcNow,
                    CreatedAt               = DateTime.UtcNow,
                });
                logger.LogInformation("Seed demo: tạo {Name} ({RoleCode})", name, roleCode);
            }
        }

        await db.SaveChangesAsync();
        // 6. Kịch bản lâm sàng mẫu (Patients, Visits, FDI, Prescriptions, Invoices, Stock)
        await ClinicalDemoDataSeeder.SeedAsync(db, logger, identityHasher);
        if (config.GetValue<bool>("Seed:Phase1"))
            await Phase1DemoSeeder.SeedAsync(db);
    }

    private static string MaskPhone(string phone)
    {
        if (phone.Length < 5) return "***";
        return phone[..2] + new string('*', phone.Length - 5) + phone[^3..];
    }
}
