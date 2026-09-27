using System.Net.Http;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Business intelligence API call. Place in: CRMFlorafern.winforms/Services/BusinessIntelligenceService.cs</summary>
    public class BusinessIntelligenceService
    {
        private readonly HttpClient _http;

        public BusinessIntelligenceService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        /// <summary>branchId: analyse one branch's sales (Enterprise), or null for the whole shop.</summary>
        public Task<ApiResult<BiSummaryDto>> GetSummaryAsync(int? branchId = null) =>
            ApiCall.SendAsync<BiSummaryDto>(
                () => _http.GetAsync("api/bi/summary" + (branchId is int b ? $"?branchId={b}" : "")));
    }
}
