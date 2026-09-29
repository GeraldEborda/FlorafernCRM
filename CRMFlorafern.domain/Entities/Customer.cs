using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace CRMFlorafern.domain.Entities;

public class Customer : ITenantOwned
{
    public int CustomerId { get; set; }

    public int TenantId { get; set; }

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string ContactNumber { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public decimal OutstandingBalance { get; set; }

    public int LoyaltyPoints { get; set; }

    /// <summary>
    /// Changes on every update (SQL Server rowversion). Saving a customer that someone else saved since it
    /// was loaded throws DbUpdateConcurrencyException, so two sales at the same moment cannot both spend
    /// the same points or both change the same balance (see api Concurrency.RetryOnceAsync).
    /// </summary>
    [Timestamp]
    public byte[] RowVersion { get; set; } = Array.Empty<byte>();

    public CustomerPreference? Preference { get; set; }

    public ICollection<CustomerOccasion> Occasions { get; set; }
        = new List<CustomerOccasion>();

    public ICollection<SalesTransaction> SalesTransactions { get; set; }
        = new List<SalesTransaction>();
}