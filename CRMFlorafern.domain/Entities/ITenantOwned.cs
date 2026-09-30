namespace CRMFlorafern.domain.Entities;

/// <summary>
/// Marks an entity whose rows belong to one shop (tenant). TenantDbContext uses it to
/// filter every query to the signed-in tenant and to stamp TenantId on new rows.
/// </summary>
public interface ITenantOwned
{
    int TenantId { get; set; }
}
