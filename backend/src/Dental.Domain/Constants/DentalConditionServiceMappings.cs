namespace Dental.Domain.Constants;

public sealed record DentalConditionServiceSuggestion(string ServiceCode, string Label);

/// <summary>Static Phase 1 suggestions approved by DL-188 and DL-192.</summary>
public static class DentalConditionServiceMappings
{
    private static readonly IReadOnlyDictionary<string, DentalConditionServiceSuggestion[]> Mapping =
        new Dictionary<string, DentalConditionServiceSuggestion[]>(StringComparer.Ordinal)
        {
            ["CARIES"] = [new("DV003", "Trám răng thẩm mỹ Composite")],
            ["PULPITIS"] = [new("DV005", "Điều trị tủy răng hàm nhiều chân")],
            ["CALCULUS"] = [new("DV002", "Cạo vôi răng và đánh bóng (2 hàm)")],
            ["GINGIVITIS"] = [new("DV013", "Điều trị viêm nướu và bôi thuốc tại chỗ")],
            ["PERIODONTITIS"] = [new("DV012", "Nạo túi nha chu / Điều trị nha chu")],
            ["IMPACTED"] = [new("DV004", "Nhổ răng khôn mọc lệch (tiểu phẫu)")]
        };

    public static bool TryGet(string conditionCode, out IReadOnlyList<DentalConditionServiceSuggestion> suggestions)
    {
        if (Mapping.TryGetValue(conditionCode, out var found))
        {
            suggestions = found;
            return true;
        }

        suggestions = Array.Empty<DentalConditionServiceSuggestion>();
        return false;
    }
}
