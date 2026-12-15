using Dental.Infrastructure.Services;
using Microsoft.IdentityModel.Tokens;

namespace Dental.Api.Configuration;

/// <summary>
/// Tạo tham số xác thực JWT Bearer gắn chặt thuật toán HS256 và độ dài khóa tối thiểu (SEC-D-006).
/// </summary>
public static class JwtAuthenticationConfiguration
{
    public static TokenValidationParameters CreateTokenValidationParameters(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var secretBytes = JwtTokenService.ResolveValidatedSecretBytes(configuration);
        return new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            RequireSignedTokens = true,
            RequireExpirationTime = true,
            ValidAlgorithms = [JwtTokenService.SigningAlgorithm],
            ValidIssuer = configuration["Jwt:Issuer"] ?? "DentalClinic",
            ValidAudience = configuration["Jwt:Audience"] ?? "DentalClinicClient",
            IssuerSigningKey = new SymmetricSecurityKey(secretBytes),
            ClockSkew = TimeSpan.Zero, // không cho phép slack thời gian
        };
    }
}
