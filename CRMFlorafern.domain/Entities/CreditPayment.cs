using System;

namespace CRMFlorafern.domain.Entities
{
    /// <summary>
    /// One payment or adjustment against a customer's outstanding balance.
    /// Kept as history so Credit & Balances can show "Adjustment History" per customer.
    /// </summary>
    public class CreditPayment : ITenantOwned
    {
        public int CreditPaymentId { get; set; }

        public int TenantId { get; set; }

        /// <summary>The branch where the payment was received.</summary>
        public int BranchId { get; set; }

        public int CustomerId { get; set; }

        /// <summary>"Payment" (customer paid part/all) or "Settle" (balance cleared in one go).</summary>
        public string Kind { get; set; } = "Payment";

        public decimal Amount { get; set; }

        public decimal BalanceBefore { get; set; }

        public decimal BalanceAfter { get; set; }

        public string? Note { get; set; }

        /// <summary>How the customer paid: Cash, GCash, PayMaya or Card. Null for payments recorded before this was asked.</summary>
        public string? PaymentMethod { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int? RecordedByUserId { get; set; }

        public Customer? Customer { get; set; }

        public Branch? Branch { get; set; }
    }
}
