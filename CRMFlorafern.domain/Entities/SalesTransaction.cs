using System;
using System.Collections.Generic;
using System.Text;

namespace CRMFlorafern.domain.Entities
{
    public class SalesTransaction : ITenantOwned
    {
        public int SalesTransactionId { get; set; }

        public int TenantId { get; set; }

        /// <summary>The branch the sale was made at (the tenant's main branch unless it is Enterprise).</summary>
        public int BranchId { get; set; }

        public int CustomerId { get; set; }

        public DateTime TransactionDate { get; set; } = DateTime.UtcNow;

        public decimal Subtotal { get; set; }

        public decimal Discount { get; set; }

        public decimal TotalAmount { get; set; }

        public decimal AmountPaid { get; set; }

        public decimal RemainingBalance { get; set; }

        public string PaymentStatus { get; set; } = "Fully Paid";

        // Payment method for this transaction (Cash, GCash, Maya, Card, etc.)
        public string PaymentMethod { get; set; } = "Cash";

        // Discount = the loyalty-points redemption (above). A manual discount is kept separately:

        /// <summary>Manual discount in pesos (after points), approved by a Manager or Owner. 0 = none.</summary>
        public decimal ManualDiscount { get; set; }

        /// <summary>Optional coupon / promo code the discount was given for (e.g. "VDAY15").</summary>
        public string? DiscountCode { get; set; }

        /// <summary>Why the discount was given. Required when there is a manual discount.</summary>
        public string? DiscountReason { get; set; }

        /// <summary>The Manager or Owner who approved the manual discount.</summary>
        public int? DiscountApprovedByUserId { get; set; }

        public Customer? Customer { get; set; }

        public Branch? Branch { get; set; }

        public ICollection<SalesDetail> SalesDetails { get; set; }
            = new List<SalesDetail>();
    }
}
