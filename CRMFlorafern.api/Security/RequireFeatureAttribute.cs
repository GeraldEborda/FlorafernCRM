using CRMFlorafern.domain.Enums;
using CRMFlorafern.domain.Tenancy;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace CRMFlorafern.api.Security;

/// <summary>
/// Blocks the request with 403 when the signed-in shop's subscription tier does not include the feature.
/// Use together with [SessionAuth], which selects the shop first:
///
///   [SessionAuth(UserRole.Owner, UserRole.Manager)]
///   [RequireFeature(Feature.BusinessIntelligence)]
///
/// Can be placed on a controller or a single action; every one found must pass.
/// The tier -> feature table lives in TierFeatures (CRMFlorafern.domain).
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequireFeatureAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
{
    public Feature Feature { get; }

    /// <summary>Runs after SessionAuth (Order 0), which fills in ITenantContext.</summary>
    public int Order => 10;

    public RequireFeatureAttribute(Feature feature)
    {
        Feature = feature;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var tenant = context.HttpContext.RequestServices.GetRequiredService<ITenantContext>();

        if (tenant.Tier is not SubscriptionTier tier || !TierFeatures.Has(tier, Feature))
        {
            var needed = TierFeatures.MinimumTierFor(Feature);

            context.Result = new ObjectResult(new
            {
                message = $"{FeatureName(Feature)} is not included in your plan. " +
                          $"It is available on the {needed} plan and above - contact Florafern to upgrade.",
                feature = Feature.ToString(),
                requiredTier = needed.ToString()
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        await next();
    }

    private static string FeatureName(Feature feature) => feature switch
    {
        Feature.MainTransaction => "Sales",
        Feature.DataCollection => "Customer data",
        Feature.BusinessIntelligence => "Business Intelligence",
        Feature.Actions => "Customer actions",
        Feature.Branching => "Branch management",
        _ => feature.ToString()
    };
}
