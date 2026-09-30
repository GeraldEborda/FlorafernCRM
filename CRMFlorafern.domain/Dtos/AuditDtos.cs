using System;

namespace CRMFlorafern.domain.Dtos;

/// <summary>The action names written to the audit log (also the filter values on the Audit Logs screen).</summary>
public static class AuditActions
{
    public const string Login = "Login";
    public const string LoginFailed = "LoginFailed";
    public const string AccountLocked = "AccountLocked";
    public const string SaleCreated = "SaleCreated";
    public const string SaleVoided = "SaleVoided";
    public const string DiscountApproved = "DiscountApproved";
    public const string DiscountApprovalFailed = "DiscountApprovalFailed";
    public const string CustomerCreated = "CustomerCreated";
    public const string CustomerUpdated = "CustomerUpdated";
    public const string CustomerStatusChanged = "CustomerStatusChanged";
    public const string CustomerDeleted = "CustomerDeleted";
    public const string BalancePayment = "BalancePayment";
    public const string BalanceSettled = "BalanceSettled";
    public const string RewardClaimed = "RewardClaimed";
    public const string RewardCreated = "RewardCreated";
    public const string RewardUpdated = "RewardUpdated";
    public const string ProductCreated = "ProductCreated";
    public const string ProductUpdated = "ProductUpdated";
    public const string ProductPriceChanged = "ProductPriceChanged";
    public const string BranchCreated = "BranchCreated";
    public const string BranchUpdated = "BranchUpdated";
    public const string BranchStatusChanged = "BranchStatusChanged";
    public const string CampaignSent = "CampaignSent";
    public const string RemindersSent = "RemindersSent";
    public const string FeedbackResolved = "FeedbackResolved";
    public const string ProfileUpdated = "ProfileUpdated";
    public const string PasswordChanged = "PasswordChanged";
    public const string StaffCreated = "StaffCreated";
    public const string StaffUpdated = "StaffUpdated";
    public const string StaffStatusChanged = "StaffStatusChanged";
    public const string PasswordReset = "PasswordReset";
    public const string OwnerPasswordReset = "OwnerPasswordReset";
    public const string ShopCreated = "ShopCreated";
    public const string ShopUpdated = "ShopUpdated";
    public const string ShopStatusChanged = "ShopStatusChanged";
    public const string PlanChanged = "PlanChanged";
    public const string SubscriptionCancelled = "SubscriptionCancelled";
    public const string ReportExported = "ReportExported";

    public static readonly string[] All =
    {
        Login, LoginFailed, AccountLocked, SaleCreated, SaleVoided, DiscountApproved, DiscountApprovalFailed, CustomerCreated, CustomerUpdated, CustomerStatusChanged, CustomerDeleted,
        BalancePayment, BalanceSettled, RewardClaimed, RewardCreated, RewardUpdated,
        ProductCreated, ProductUpdated, ProductPriceChanged, BranchCreated, BranchUpdated, BranchStatusChanged,
        CampaignSent, RemindersSent, FeedbackResolved,
        StaffCreated, StaffUpdated, StaffStatusChanged, PasswordReset, OwnerPasswordReset, ProfileUpdated, PasswordChanged,
        ShopCreated, ShopUpdated, ShopStatusChanged, PlanChanged, SubscriptionCancelled, ReportExported
    };

    /// <summary>"SaleCreated" -> "Sale created".</summary>
    public static string Label(string action) => action switch
    {
        Login => "Signed in",
        LoginFailed => "Sign-in failed",
        AccountLocked => "Account locked",
        SaleCreated => "Sale recorded",
        SaleVoided => "Sale voided",
        DiscountApproved => "Discount approved",
        DiscountApprovalFailed => "Discount approval failed",
        CustomerCreated => "Customer added",
        CustomerUpdated => "Customer edited",
        CustomerStatusChanged => "Customer (de)activated",
        CustomerDeleted => "Customer deleted",
        BalancePayment => "Balance payment recorded",
        BalanceSettled => "Balance settled",
        RewardClaimed => "Reward claimed",
        RewardCreated => "Reward added",
        RewardUpdated => "Reward edited",
        ProductCreated => "Product added",
        ProductUpdated => "Product edited",
        ProductPriceChanged => "Product price changed",
        BranchCreated => "Branch added",
        BranchUpdated => "Branch edited",
        BranchStatusChanged => "Branch (de)activated",
        CampaignSent => "Campaign sent",
        RemindersSent => "Reminders sent",
        FeedbackResolved => "Feedback resolved",
        ProfileUpdated => "Profile updated",
        PasswordChanged => "Password changed",
        StaffCreated => "Staff account created",
        StaffUpdated => "Staff account edited",
        StaffStatusChanged => "Staff account (de)activated",
        PasswordReset => "Password reset",
        OwnerPasswordReset => "Owner password reset",
        ShopCreated => "Shop created",
        ShopUpdated => "Shop edited",
        ShopStatusChanged => "Shop (de)activated",
        PlanChanged => "Plan changed",
        SubscriptionCancelled => "Subscription cancelled",
        ReportExported => "Report exported",
        _ => action
    };
}

public class AuditLogDto
{
    public long AuditLogId { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? TenantId { get; set; }

    /// <summary>Shown to the Super Admin; empty for platform-wide entries.</summary>
    public string TenantName { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string Action { get; set; } = string.Empty;
    public string ActionLabel { get; set; } = string.Empty;
    public string? EntityType { get; set; }
    public int? EntityId { get; set; }
    public string Details { get; set; } = string.Empty;
}
