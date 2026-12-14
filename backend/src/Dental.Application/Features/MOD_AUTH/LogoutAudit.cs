using System.Security.Cryptography;

namespace Dental.Application.Features.MOD_AUTH;

public static class LogoutAudit
{
    public static string DetailFor(Guid sessionId)
    {
        var fingerprint = Convert.ToHexString(SHA256.HashData(sessionId.ToByteArray()));
        return $$"""{"action":"user_logout","sessionFingerprint":"{{fingerprint}}"}""";
    }
}
