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

        public Task<ApiResult<BiSummaryDto>> GetSummaryAsync() =>
            ApiCall.SendAsync<BiSummaryDto>(
                () => _http.GetAsync("api/bi/summary"));
    }
}
