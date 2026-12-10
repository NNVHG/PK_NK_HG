using System.Globalization;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Primitives;
using Npgsql;

namespace Dental.Api.Configuration;

/// <summary>
/// Chuẩn hóa chuỗi kết nối PostgreSQL URI (Neon/Render) và danh sách CORS origin cho môi trường hosting.
/// </summary>
public static class HostingConfigurationHelper
{
    private static readonly string[] DefaultDevOrigins =
    [
        "http://localhost:5173",
        "http://127.0.0.1:5173"
    ];

    private static readonly char[] OriginSeparators = [',', ';', ' ', '\r', '\n', '\t'];

    /// <summary>
    /// Chuyển URI dạng postgres:// hoặc postgresql:// sang connection string của Npgsql; giữ nguyên chuỗi key-value cục bộ.
    /// </summary>
    public static string? NormalizeConnectionString(string? rawConnectionString)
    {
        if (string.IsNullOrWhiteSpace(rawConnectionString))
            return rawConnectionString;

        var trimmed = rawConnectionString.Trim();
        if (!trimmed.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return rawConnectionString;
        }

        var uri = new Uri(trimmed);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/'))
        };

        if (!string.IsNullOrEmpty(uri.UserInfo))
        {
            var userInfoParts = uri.UserInfo.Split(':', 2);
            if (!string.IsNullOrEmpty(userInfoParts[0]))
                builder.Username = Uri.UnescapeDataString(userInfoParts[0]);
            if (userInfoParts.Length == 2)
                builder.Password = Uri.UnescapeDataString(userInfoParts[1]);
        }

        var query = QueryHelpers.ParseQuery(uri.Query);

        builder.SslMode = TryGetQueryValue(query, "sslmode", out var sslModeRaw) &&
                          TryParseSslMode(sslModeRaw, out var parsedSslMode)
            ? parsedSslMode
            : SslMode.Require;

        if (TryGetQueryValue(query, "channel_binding", out var channelBindingRaw) &&
            TryParseChannelBinding(channelBindingRaw, out var parsedChannelBinding))
        {
            builder.ChannelBinding = parsedChannelBinding;
        }

        if (TryGetQueryValue(query, "pooling", out var poolingRaw) &&
            bool.TryParse(poolingRaw, out var pooling))
        {
            builder.Pooling = pooling;
        }

        if ((TryGetQueryValue(query, "timeout", out var timeoutRaw) ||
             TryGetQueryValue(query, "connect_timeout", out timeoutRaw)) &&
            int.TryParse(timeoutRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var timeoutSeconds) &&
            timeoutSeconds >= 0)
        {
            builder.Timeout = timeoutSeconds;
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// Lấy danh sách origin hợp lệ cho CORS từ cấu hình; giữ mặc định localhost:5173 trong Development.
    /// </summary>
    public static string[] GetAllowedCorsOrigins(IConfiguration configuration, bool isDevelopment)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var origins = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddCandidate(string? candidate)
        {
            if (TryNormalizeOrigin(candidate, out var normalized) && seen.Add(normalized))
                origins.Add(normalized);
        }

        var arrayValues = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>();
        if (arrayValues is not null)
        {
            foreach (var item in arrayValues)
                AddCandidate(item);
        }

        var singleValue = configuration["Cors:AllowedOrigins"];
        if (!string.IsNullOrWhiteSpace(singleValue))
        {
            foreach (var item in singleValue.Split(OriginSeparators, StringSplitOptions.RemoveEmptyEntries))
                AddCandidate(item);
        }

        if (origins.Count == 0)
            return [.. DefaultDevOrigins];

        if (isDevelopment)
        {
            foreach (var devOrigin in DefaultDevOrigins)
                AddCandidate(devOrigin);
        }

        return [.. origins];
    }

    private static bool TryNormalizeOrigin(string? candidate, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(candidate))
            return false;

        var trimmed = candidate.Trim().TrimEnd('/');
        if (trimmed == "*")
            return false;

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var uri))
            return false;

        if (uri.Scheme is not ("http" or "https"))
            return false;

        if (!string.IsNullOrEmpty(uri.Query) || !string.IsNullOrEmpty(uri.Fragment))
            return false;

        if (uri.AbsolutePath is not ("" or "/"))
            return false;

        normalized = uri.GetLeftPart(UriPartial.Authority);
        return true;
    }

    private static bool TryGetQueryValue(Dictionary<string, StringValues> query, string key, out string value)
    {
        foreach (var pair in query)
        {
            if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase))
            {
                var first = pair.Value.FirstOrDefault();
                if (!string.IsNullOrWhiteSpace(first))
                {
                    value = first.Trim();
                    return true;
                }
            }
        }

        value = string.Empty;
        return false;
    }

    private static bool TryParseSslMode(string raw, out SslMode sslMode)
    {
        var normalized = raw.Replace("-", string.Empty, StringComparison.Ordinal);
        return Enum.TryParse(normalized, ignoreCase: true, out sslMode);
    }

    private static bool TryParseChannelBinding(string raw, out ChannelBinding channelBinding)
    {
        var normalized = raw.Replace("-", string.Empty, StringComparison.Ordinal)
                            .Replace("_", string.Empty, StringComparison.Ordinal);
        return Enum.TryParse(normalized, ignoreCase: true, out channelBinding);
    }
}
