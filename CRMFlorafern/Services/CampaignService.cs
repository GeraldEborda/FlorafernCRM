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

        /// <summary>One campaign, to follow an Email campaign while it is Sending.</summary>
        public Task<ApiResult<CampaignDto>> GetAsync(int campaignId) =>
            ApiCall.SendAsync<CampaignDto>(
                () => _http.GetAsync($"api/campaigns/{campaignId}"));

        /// <summary>Whether the server can send email, and the demo redirect address if one is set.</summary>
        public Task<ApiResult<CampaignEmailSettingsDto>> GetEmailSettingsAsync() =>
            ApiCall.SendAsync<CampaignEmailSettingsDto>(
                () => _http.GetAsync("api/campaigns/email-settings"));

        /// <summary>
        /// Email campaigns: starts sending. Returns at once with Status = Sending; follow it with GetAsync.
        /// </summary>
        public Task<ApiResult<CampaignDto>> SendEmailAsync(int campaignId) =>
            ApiCall.SendAsync<CampaignDto>(
                () => _http.PostAsync($"api/campaigns/{campaignId}/send-email", null));

        /// <summary>SMS / Facebook campaigns: records the campaign as sent (staff sent the messages themselves).</summary>
        public Task<ApiResult<CampaignDto>> MarkAsSentAsync(int campaignId) =>
            ApiCall.SendAsync<CampaignDto>(
                () => _http.PostAsync($"api/campaigns/{campaignId}/send", null));
    }
}
