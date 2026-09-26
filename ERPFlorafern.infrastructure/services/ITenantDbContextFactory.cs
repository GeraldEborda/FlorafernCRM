using System.Threading.Tasks;
using CRMFlorafern.infrastructure.data;

namespace CRMFlorafern.infrastructure.services
{
    public interface ITenantDbContextFactory
    {
        Task<TenantErpDbContext> CreateAsync(int companyId);
    }
}
