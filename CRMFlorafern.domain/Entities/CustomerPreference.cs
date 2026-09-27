using System;
using System.Collections.Generic;
using System.Text;

namespace CRMFlorafern.domain.Entities;

public class CustomerPreference : ITenantOwned
{
    public int CustomerPreferenceId { get; set; }

    public int TenantId { get; set; }

    public int CustomerId { get; set; }

    public string PreferredFlowerTypes { get; set; } = string.Empty;

    public string PreferredColors { get; set; } = string.Empty;

    public string ArrangementPreferences { get; set; } = string.Empty;

    public string Notes { get; set; } = string.Empty;

    public bool MarketingConsent { get; set; }

    public bool PrivacyConsent { get; set; }

    public DateTime? ConsentDate { get; set; }

    public Customer? Customer { get; set; }
}