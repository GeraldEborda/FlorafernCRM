namespace CRMFlorafern.api.Sales;

/// <summary>
/// Payment methods, spelled one way everywhere: recording a sale (SalesController) and grouping sales
/// by method (BI payment mix, Reports "Payment methods").
/// </summary>
public static class PaymentMethods
{
    public static readonly string[] All = { "Cash", "GCash", "PayMaya", "Card" };

    /// <summary>The standard spelling ("gcash" → "GCash", "Maya" → "PayMaya"), or null when it is not a known method.</summary>
    public static string? Normalize(string? method)
    {
        string m = (method ?? string.Empty).Trim();

        if (m.Equals("Maya", StringComparison.OrdinalIgnoreCase))
            return "PayMaya";

        return All.FirstOrDefault(x => x.Equals(m, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>For grouping stored sales: the standard spelling, "Cash" when empty, otherwise the text as stored.</summary>
    public static string ForDisplay(string? method) =>
        Normalize(method) ?? (string.IsNullOrWhiteSpace(method) ? "Cash" : method.Trim());
}
