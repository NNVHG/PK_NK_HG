namespace Dental.Api.Features.MOD_BIL;

internal static class VnpayCallbackQuery
{
    public static bool TryRead(HttpRequest request, out Dictionary<string, string> fields)
    {
        fields = new(StringComparer.Ordinal);
        if (request.QueryString.Value?.Length > 4096 || request.Query.Count > 24) return false;
        foreach (var entry in request.Query)
        {
            if (!entry.Key.StartsWith("vnp_", StringComparison.Ordinal) || entry.Value is { Count: 1 } && entry.Value[0] == "")
                continue;
            if (entry.Key.Length > 48 || entry.Value.Count != 1 || entry.Value[0] is not { Length: <= 512 } value)
                return false;
            fields.Add(entry.Key, value);
        }
        return fields.Count > 0;
    }
}
