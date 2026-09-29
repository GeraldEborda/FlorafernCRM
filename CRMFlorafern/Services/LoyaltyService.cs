using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Loyalty &amp; Rewards API calls. Place in: CRMFlorafern.winforms/Services/LoyaltyService.cs</summary>
    public class LoyaltyService
    {
        private readonly HttpClient _http;

        public LoyaltyService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<LoyaltySummaryDto>> GetSummaryAsync() =>
            ApiCall.SendAsync<LoyaltySummaryDto>(
                () => _http.GetAsync("api/loyalty/summary"));

        public Task<ApiResult<List<LoyaltyRewardDto>>> GetRewardsAsync() =>
            ApiCall.SendAsync<List<LoyaltyRewardDto>>(
                () => _http.GetAsync("api/loyalty/rewards"));

        public Task<ApiResult<LoyaltyRewardDto>> CreateRewardAsync(SaveRewardRequest request) =>
            ApiCall.SendAsync<LoyaltyRewardDto>(
                () => _http.PostAsJsonAsync("api/loyalty/rewards", request));

        public Task<ApiResult<LoyaltyRewardDto>> UpdateRewardAsync(int id, SaveRewardRequest request) =>
            ApiCall.SendAsync<LoyaltyRewardDto>(
                () => _http.PutAsJsonAsync($"api/loyalty/rewards/{id}", request));

        public Task<ApiResult<object>> SetActiveAsync(int id, bool isActive) =>
            ApiCall.SendAsync<object>(
                () => _http.PutAsJsonAsync($"api/loyalty/rewards/{id}/active", isActive));

        /// <summary>Redeems the reward for the customer: spends their points and records the claim.</summary>
        public Task<ApiResult<LoyaltyRewardDto>> ClaimAsync(int id, int customerId) =>
            ApiCall.SendAsync<LoyaltyRewardDto>(
                () => _http.PostAsJsonAsync($"api/loyalty/rewards/{id}/claim",
                    new ClaimRewardRequest { CustomerId = customerId }));

        public Task<ApiResult<List<LoyaltyHistoryItemDto>>> GetHistoryAsync() =>
            ApiCall.SendAsync<List<LoyaltyHistoryItemDto>>(
                () => _http.GetAsync("api/loyalty/history"));
    }
}
