using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Credit &amp; Balances API calls.</summary>
    public class CreditService
    {
        private readonly HttpClient _http;

        public CreditService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<CreditSummaryDto>> GetSummaryAsync() =>
            ApiCall.SendAsync<CreditSummaryDto>(
                () => _http.GetAsync("api/credit/summary"));

        public Task<ApiResult<CreditHistoryDto>> GetHistoryAsync(int customerId) =>
            ApiCall.SendAsync<CreditHistoryDto>(
                () => _http.GetAsync($"api/credit/{customerId}/history"));

        /// <param name="branchId">The branch picked in the header; null = the user's working branch.</param>
        public Task<ApiResult<CreditHistoryItemDto>> PayAsync(int customerId, decimal amount, string? note, int? branchId) =>
            ApiCall.SendAsync<CreditHistoryItemDto>(
                () => _http.PostAsJsonAsync(
                    $"api/credit/{customerId}/pay",
                    new RecordPaymentRequest { Amount = amount, Note = note, BranchId = branchId }));

        /// <param name="branchId">The branch picked in the header; null = the user's working branch.</param>
        public Task<ApiResult<CreditHistoryItemDto>> SettleAsync(int customerId, string? note, int? branchId) =>
            ApiCall.SendAsync<CreditHistoryItemDto>(
                () => _http.PostAsJsonAsync(
                    $"api/credit/{customerId}/settle",
                    new RecordPaymentRequest { Note = note, BranchId = branchId }));
    }
}
