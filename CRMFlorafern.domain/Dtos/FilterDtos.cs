using System;
using System.Collections.Generic;
using System.Globalization;

namespace CRMFlorafern.domain.Dtos;

// Filters for the Sales Transactions and Customers lists. The API binds them from the query string
// ([FromQuery]); the WinForms app builds that query string with ToQueryString().

/// <summary>GET api/sales filters. Every field is optional.</summary>
public class SalesFilter
{
    /// <summary>First day, local date, inclusive.</summary>
    public DateTime? From { get; set; }

    /// <summary>Last day, local date, inclusive.</summary>
    public DateTime? To { get; set; }

    /// <summary>"Fully Paid", "Partial" or "Credit" (payment status of sales that count), or "Voided".</summary>
    public string? Status { get; set; }

    /// <summary>Enterprise shops: one branch. Staff tied to a branch always get their own.</summary>
    public int? BranchId { get; set; }

    /// <summary>Customer name, or a transaction reference such as "TXN-000123" or "123".</summary>
    public string? Search { get; set; }

    public string ToQueryString()
    {
        var q = new List<string>();

        if (From is DateTime f) q.Add("from=" + f.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (To is DateTime t) q.Add("to=" + t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        if (!string.IsNullOrWhiteSpace(Status)) q.Add("status=" + Uri.EscapeDataString(Status));
        if (BranchId is int b) q.Add("branchId=" + b);
        if (!string.IsNullOrWhiteSpace(Search)) q.Add("search=" + Uri.EscapeDataString(Search.Trim()));

        return string.Join("&", q);
    }
}

/// <summary>GET api/customers filters. Every field is optional; no filters = every customer.</summary>
public class CustomerFilter
{
    /// <summary>"Active" or "Inactive".</summary>
    public string? Status { get; set; }

    /// <summary>A loyalty tier by lifetime spend: Bronze, Silver, Gold or Platinum.</summary>
    public string? Tier { get; set; }

    /// <summary>When they last bought: one of LastPurchaseOptions.</summary>
    public string? LastPurchase { get; set; }

    /// <summary>Name, email, phone or address.</summary>
    public string? Search { get; set; }

    public string ToQueryString()
    {
        var q = new List<string>();

        if (!string.IsNullOrWhiteSpace(Status)) q.Add("status=" + Uri.EscapeDataString(Status));
        if (!string.IsNullOrWhiteSpace(Tier)) q.Add("tier=" + Uri.EscapeDataString(Tier));
        if (!string.IsNullOrWhiteSpace(LastPurchase)) q.Add("lastPurchase=" + Uri.EscapeDataString(LastPurchase));
        if (!string.IsNullOrWhiteSpace(Search)) q.Add("search=" + Uri.EscapeDataString(Search.Trim()));

        return string.Join("&", q);
    }
}

/// <summary>The "Last purchase" filter choices (value, label).</summary>
public static class LastPurchaseOptions
{
    public const string Within30 = "30";
    public const string Within90 = "90";
    public const string Within180 = "180";
    public const string Over180 = "over180";
    public const string Never = "never";

    public static readonly (string Value, string Label)[] All =
    {
        (Within30, "In the last 30 days"),
        (Within90, "31-90 days ago"),
        (Within180, "91-180 days ago"),
        (Over180, "Over 180 days ago"),
        (Never, "Never bought")
    };
}
