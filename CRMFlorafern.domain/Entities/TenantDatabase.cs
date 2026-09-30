using System;

namespace CRMFlorafern.domain.Entities;

/// <summary>
/// Where a shop's data lives (master database). Every shop has its own database, named
/// "FlorafernCRM_&lt;shop code&gt;" (e.g. FlorafernCRM_bloom_corner); the API reads this table to connect
/// each request to the signed-in shop's database and nothing else.
/// </summary>
public class TenantDatabase
{
    /// <summary>The shop (one database per shop).</summary>
    public int TenantId { get; set; }

    /// <summary>Letters, digits and underscores only. Put into ConnectionStrings:TenantTemplate.</summary>
    public string DatabaseName { get; set; } = string.Empty;

    /// <summary>"Ready" once the database exists and has the tenant tables.</summary>
    public string Status { get; set; } = "Ready";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public Tenant? Tenant { get; set; }
}
