using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CRMFlorafern.domain.Dtos;

// =============================================================
// Shared between CRMFlorafern.api and CRMFlorafern.winforms.
// =============================================================

/// <summary>One row in the Customers grid (includes purchase aggregates).</summary>
public class CustomerListItemDto
{
    public int CustomerId { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string ContactNumber { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public int LoyaltyPoints { get; set; }
    public decimal OutstandingBalance { get; set; }

    public int PurchaseCount { get; set; }
    public decimal TotalSpent { get; set; }
    public DateTime? LastPurchaseDate { get; set; }

    [JsonIgnore]
    public string FullName => $"{FirstName} {LastName}".Trim();

    /// <summary>Bronze, Silver, Gold or Platinum, by lifetime spend.</summary>
    [JsonIgnore]
    public string LoyaltyTier => CRMFlorafern.domain.Loyalty.LoyaltyTiers.Of(TotalSpent);

    [JsonIgnore]
    public string Initials
    {
        get
        {
            string f = string.IsNullOrWhiteSpace(FirstName) ? "" : FirstName.Trim().Substring(0, 1);
            string l = string.IsNullOrWhiteSpace(LastName) ? "" : LastName.Trim().Substring(0, 1);
            string s = (f + l).ToUpperInvariant();
            return s.Length == 0 ? "?" : s;
        }
    }
}

/// <summary>Full customer profile: preferences, occasions and purchase history.</summary>
public class CustomerDetailDto : CustomerListItemDto
{
    public DateTime CreatedAt { get; set; }

    // Chips are stored as comma-separated text, e.g. "Roses, Tulips"
    public string PreferredFlowerTypes { get; set; } = string.Empty;
    public string PreferredColors { get; set; } = string.Empty;
    public string ArrangementPreferences { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;

    public bool MarketingConsent { get; set; }
    public bool PrivacyConsent { get; set; }
    public DateTime? ConsentDate { get; set; }

    public List<OccasionDto> Occasions { get; set; } = new();
    public List<PurchaseHistoryItemDto> Purchases { get; set; } = new();
}

public class OccasionDto
{
    /// <summary>0 = new occasion.</summary>
    public int OccasionId { get; set; }
    public string? OccasionType { get; set; }          // Birthday, Anniversary, Other
    public string? PersonAssociated { get; set; }
    public DateTime OccasionDate { get; set; }
    public bool ReminderEnabled { get; set; }
}

public class PurchaseHistoryItemDto
{
    public int SalesTransactionId { get; set; }
    public DateTime TransactionDate { get; set; }
    public string Items { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal RemainingBalance { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;

    [JsonIgnore]
    public string Reference => $"TXN-{SalesTransactionId:D6}";
}

/// <summary>
/// 409 answer to POST api/customers: an active customer in the shop already has that contact number.
/// </summary>
public class DuplicateCustomerDto
{
    public string Message { get; set; } = string.Empty;
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
}

/// <summary>
/// Body for POST (create) and PUT (update).
/// Strings are nullable on purpose: the API validates them and returns friendly messages
/// instead of the generic automatic model-validation error.
/// </summary>
public class CustomerSaveRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? ContactNumber { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }

    public string? PreferredFlowerTypes { get; set; }
    public string? PreferredColors { get; set; }
    public string? ArrangementPreferences { get; set; }
    public string? Notes { get; set; }

    public bool MarketingConsent { get; set; }
    public bool PrivacyConsent { get; set; }

    public List<OccasionDto> Occasions { get; set; } = new();
}

public class SetCustomerStatusRequest
{
    public bool IsActive { get; set; }
}