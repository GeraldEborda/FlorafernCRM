using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CRMFlorafern.domain.Dtos;

// Place in: CRMFlorafern.domain/Dtos/SalesDtos.cs
// NOTE: CreateSaleRequest now lives here. Delete the old CreateSaleRequest / CreateSaleItemRequest
// classes from the old SalesController.cs and the old SaleItemRequest from SalesForm.cs
// (both files are replaced by the new versions, so this happens automatically).

public class ProductDto
{
    public int ProductId { get; set; }
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public bool IsActive { get; set; } = true;
}

/// <summary>Add or edit a product (Owner/Manager). The shop is always the signed-in user's.</summary>
public class SaveProductRequest
{
    public string ProductCode { get; set; } = string.Empty;
    public string ProductName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
}

public class SetProductStatusRequest
{
    public bool IsActive { get; set; }
}

/// <summary>One row of the Sales Transactions grid.</summary>
public class SaleListItemDto
{
    public int SalesTransactionId { get; set; }
    public DateTime TransactionDate { get; set; }
    public int CustomerId { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string Items { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal RemainingBalance { get; set; }
    public string PaymentStatus { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;

    /// <summary>Approved manual discount (Discount above is the points redemption).</summary>
    public decimal ManualDiscount { get; set; }
    public string? DiscountCode { get; set; }
    public string? DiscountReason { get; set; }

    public int BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;

    /// <summary>"Completed" or "Voided". Voided sales are listed (greyed out) but count nowhere.</summary>
    public string Status { get; set; } = "Completed";
    public DateTime? VoidedAt { get; set; }
    public string? VoidReason { get; set; }

    [JsonIgnore]
    public bool IsVoided => Status == "Voided";

    [JsonIgnore]
    public string Reference => $"TXN-{SalesTransactionId:D6}";

    /// <summary>Every ₱100 spent = 1 loyalty point.</summary>
    [JsonIgnore]
    public int PointsEarned => (int)Math.Floor(TotalAmount / 100m);
}

public class VoidSaleRequest
{
    /// <summary>Why the sale is voided (required, up to 200 characters).</summary>
    public string? Reason { get; set; }
}

public class CreateSaleRequest
{
    public int CustomerId { get; set; }

    /// <summary>Cash, GCash, PayMaya or Card.</summary>
    public string? PaymentMethod { get; set; }

    /// <summary>How much the customer pays now (0 = credit, less than total = partial).</summary>
    public decimal AmountPaid { get; set; }

    /// <summary>0 or a multiple of 100. Each point is worth ₱1 off.</summary>
    public int PointsToRedeem { get; set; }

    // ---- manual discount (optional; needs Manager/Owner approval) ----

    /// <summary>"Percent" or "Amount" (pesos). Ignored when DiscountValue is 0.</summary>
    public string? DiscountType { get; set; }

    /// <summary>The percentage (e.g. 10) or peso amount (e.g. 150). Applied after points. 0 = no discount.</summary>
    public decimal DiscountValue { get; set; }

    /// <summary>Optional coupon / promo code, e.g. "VDAY15".</summary>
    public string? DiscountCode { get; set; }

    /// <summary>Required with a discount: why it is given.</summary>
    public string? DiscountReason { get; set; }

    /// <summary>
    /// A Florist's discount must be approved on the spot by a Manager or Owner, who types their own sign-in
    /// here. Managers and Owners approve their own discounts and leave these empty.
    /// </summary>
    public string? ApproverUsername { get; set; }
    public string? ApproverPassword { get; set; }

    /// <summary>
    /// Enterprise shops: the branch the sale is made at. Ignored for staff assigned to one branch
    /// (their sales always go to their branch). Null = the user's working branch.
    /// </summary>
    public int? BranchId { get; set; }

    public List<CreateSaleItemRequest> Items { get; set; } = new();
}

public class CreateSaleItemRequest
{
    public int ProductId { get; set; }
    public int Quantity { get; set; }
}

public class SaleReceiptDto
{
    public int SalesTransactionId { get; set; }
    public DateTime TransactionDate { get; set; }
    public string CustomerName { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
    public string BranchName { get; set; } = string.Empty;

    public decimal Subtotal { get; set; }
    public decimal PointsDiscount { get; set; }
    public decimal ManualDiscount { get; set; }
    public string? DiscountCode { get; set; }
    public string? DiscountApprovedBy { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal AmountPaid { get; set; }
    public decimal RemainingBalance { get; set; }

    public int PointsEarned { get; set; }
    public int PointsRedeemed { get; set; }
    public int NewPointsBalance { get; set; }

    public List<ReceiptLineDto> Lines { get; set; } = new();

    [JsonIgnore]
    public string Reference => $"TXN-{SalesTransactionId:D6}";
}

public class ReceiptLineDto
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal Subtotal { get; set; }
}
