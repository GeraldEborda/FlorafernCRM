using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Marketing Campaigns (Small and Enterprise plans).</summary>
    public class CampaignService
    {
        private readonly HttpClient _http;

        public CampaignService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<CampaignDto>>> GetAllAsync() =>
            ApiCall.SendAsync<List<CampaignDto>>(
                () => _http.GetAsync("api/campaigns"));

        public Task<ApiResult<List<CampaignAudienceDto>>> GetAudiencesAsync() =>
            ApiCall.SendAsync<List<CampaignAudienceDto>>(
                () => _http.GetAsync("api/campaigns/audiences"));

        public Task<ApiResult<List<CampaignRecipientDto>>> GetRecipientsAsync(int campaignId) =>
            ApiCall.SendAsync<List<CampaignRecipientDto>>(
                () => _http.GetAsync($"api/campaigns/{campaignId}/recipients"));

        public Task<ApiResult<CampaignDto>> CreateAsync(SaveCampaignRequest request) =>
            ApiCall.SendAsync<CampaignDto>(
                () => _http.PostAsJsonAsync("api/campaigns", request));

        public Task<ApiResult<CampaignDto>> UpdateAsync(int campaignId, SaveCampaignRequest request) =>
            ApiCall.SendAsync<CampaignDto>(
                () => _http.PutAsJsonAsync($"api/campaigns/{campaignId}", request));

        public Task<ApiResult<object>> DeleteAsync(int campaignId) =>
            ApiCall.SendAsync<object>(
                () => _http.DeleteAsync($"api/campaigns/{campaignId}"));

        /// <summary>Records the campaign as sent (the app does not send messages itself).</summary>
        public Task<ApiResult<CampaignDto>> MarkAsSentAsync(int campaignId) =>
            ApiCall.SendAsync<CampaignDto>(
                () => _http.PostAsync($"api/campaigns/{campaignId}/send", null));
    }
}
