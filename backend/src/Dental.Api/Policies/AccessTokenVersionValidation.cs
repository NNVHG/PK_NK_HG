using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Dental.Application.Common;
using Dental.Application.Features.MOD_AUTH;
using Dental.Domain.Constants;
using Dental.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;

namespace Dental.Api.Policies;

public static class AccessTokenVersionValidation
{
    public static async Task ValidateAsync(TokenValidatedContext context)
    {
        var id = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var version = context.Principal?.FindFirst("token_version")?.Value ?? "0";
        if (!int.TryParse(id, out var userId) || !int.TryParse(version, out var tokenVersion) || tokenVersion < 0 ||
            !Guid.TryParseExact(context.Principal?.FindFirst(JwtRegisteredClaimNames.Jti)?.Value, "D", out var sessionId))
        {
            context.Fail("Phiên đăng nhập không còn hiệu lực.");
            return;
        }

        var services = context.HttpContext.RequestServices;
        var clock = services.GetService<VietnamClock>() ?? new VietnamClock(TimeProvider.System);
        var cutoff = PatientAccountAge.LatestEligibleBirthDate(clock.Today);
        var db = services.GetRequiredService<DentalDbContext>();
        var logoutDetail = LogoutAudit.DetailFor(sessionId);
        var valid = await db.Users.AnyAsync(x =>
            x.UserId == userId && x.IsActive && x.TokenVersion == tokenVersion && !x.RequiresPhoneActivation &&
            (x.Role.RoleCode != RoleCodes.Patient ||
             (x.Patient != null ? x.Patient.DateOfBirth <= cutoff : x.DateOfBirth == null || x.DateOfBirth <= cutoff)) &&
            !db.AuditLogs.Any(log => log.UserId == userId && log.EntityType == "User" &&
                log.Action == AuditActions.Logout && log.Detail == logoutDetail),
            context.HttpContext.RequestAborted);
        if (!valid)
            context.Fail("Phiên đăng nhập không còn hiệu lực.");
    }
}
