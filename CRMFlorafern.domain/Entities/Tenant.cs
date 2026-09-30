using System;
using System.Collections.Generic;

using CRMFlorafern.domain.Enums;

namespace CRMFlorafern.domain.Entities;

/// <summary>
/// One flower shop subscribed to Florafern CRM. Every customer, product, sale, etc. belongs to a tenant.
/// Tier is the shop's current plan and decides which features it can use; Subscriptions keeps the history.
/// </summary>
public class Tenant
{
    public int TenantId { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Short unique code, e.g. "bloom-davao".</summary>
    public string Slug { get; set; } = string.Empty;

    public SubscriptionTier Tier { get; set; } = SubscriptionTier.Micro;

    /// <summary>Inactive shops cannot sign in (set by the Super Admin).</summary>
    public bool IsActive { get; set; } = true;

    public string ContactEmail { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Where this shop's own data lives (its branches, customers, sales... are in that database).</summary>
    public TenantDatabase? Database { get; set; }

    public ICollection<Subscription> Subscriptions { get; set; } = new List<Subscription>();

    public ICollection<User> Users { get; set; } = new List<User>();
}
