using System.Net.Http;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Loads the dashboard numbers. Place in: CRMFlorafern.winforms/Services/DashboardService.cs</summary>
    public class DashboardService
    {
        private readonly HttpClient _http;

        public DashboardService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        /// <summary>branchId: one branch's sales (Enterprise), or null for the whole shop.</summary>
        public Task<ApiResult<DashboardSummaryDto>> GetSummaryAsync(int? branchId = null) =>
            ApiCall.SendAsync<DashboardSummaryDto>(
                () => _http.GetAsync("api/dashboard/summary" + (branchId is int b ? $"?branchId={b}" : "")));
    }
}
