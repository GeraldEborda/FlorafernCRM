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

        public Task<ApiResult<DashboardSummaryDto>> GetSummaryAsync() =>
            ApiCall.SendAsync<DashboardSummaryDto>(
                () => _http.GetAsync("api/dashboard/summary"));
    }
}
