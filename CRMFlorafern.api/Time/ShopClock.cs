namespace CRMFlorafern.api.Time;

/// <summary>
/// The shops' local time: Asia/Manila (UTC+8, no daylight saving), whatever time zone the server runs in.
/// Dates are stored in UTC; days and months shown to users (Dashboard, BI, Reports, filters, occasions)
/// are the local ones, so every conversion goes through here.
/// </summary>
public static class ShopClock
{
    public static readonly TimeZoneInfo Zone = FindZone();

    /// <summary>Local (Manila) time of a UTC timestamp.</summary>
    public static DateTime ToLocal(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Zone);

    /// <summary>UTC time of a local (Manila) time, e.g. the start of a local day for a database filter.</summary>
    public static DateTime ToUtc(DateTime local) =>
        TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(local, DateTimeKind.Unspecified), Zone);

    public static DateTime Now => ToLocal(DateTime.UtcNow);

    public static DateTime Today => Now.Date;

    /// <summary>First day of the local month, monthsBack months before the current one.</summary>
    public static DateTime MonthStart(int monthsBack = 0)
    {
        DateTime now = Now;
        return new DateTime(now.Year, now.Month, 1).AddMonths(-monthsBack);
    }

    private static TimeZoneInfo FindZone()
    {
        // IANA id (Linux, .NET on Windows with ICU), then the Windows id for UTC+8 without DST.
        foreach (string id in new[] { "Asia/Manila", "Singapore Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone))
                return zone;
        }

        return TimeZoneInfo.CreateCustomTimeZone("Asia/Manila", TimeSpan.FromHours(8), "Philippine Time", "Philippine Time");
    }
}
