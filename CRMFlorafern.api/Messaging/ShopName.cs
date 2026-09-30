using CRMFlorafern.infrastructure.data;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Messaging;

/// <summary>The shop's name for {ShopName} in customer-facing messages (see domain MessageTemplate).</summary>
internal static class ShopName
{
    public static async Task<string> OfAsync(MasterDbContext master, int? tenantId) =>
        await master.Tenants
            .AsNoTracking()
            .Where(t => t.TenantId == tenantId)
            .Select(t => t.Name)
            .FirstOrDefaultAsync()
        ?? "our shop";
}
