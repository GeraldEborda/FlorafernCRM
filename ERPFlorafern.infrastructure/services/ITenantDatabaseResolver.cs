using System.Threading.Tasks;
using CRMFlorafern.infrastructure.services;

namespace CRMFlorafern.infrastructure.services
{
    public interface ITenantDatabaseResolver
    {
        Task<TenantDatabaseInfo> GetDatabaseInfoAsync(int companyId);
    }
}
