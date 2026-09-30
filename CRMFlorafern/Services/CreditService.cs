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

        /// <param name="method">Cash, GCash, PayMaya or Card.</param>
        /// <param name="branchId">The branch picked in the header; null = the user's working branch.</param>
        public Task<ApiResult<CreditReceiptDto>> PayAsync(int customerId, decimal amount, string method, string? note, int? branchId) =>
            ApiCall.SendAsync<CreditReceiptDto>(
                () => _http.PostAsJsonAsync(
                    $"api/credit/{customerId}/pay",
                    new RecordPaymentRequest { Amount = amount, PaymentMethod = method, Note = note, BranchId = branchId }));

        /// <param name="method">Cash, GCash, PayMaya or Card.</param>
        /// <param name="branchId">The branch picked in the header; null = the user's working branch.</param>
        public Task<ApiResult<CreditReceiptDto>> SettleAsync(int customerId, string method, string? note, int? branchId) =>
            ApiCall.SendAsync<CreditReceiptDto>(
                () => _http.PostAsJsonAsync(
                    $"api/credit/{customerId}/settle",
                    new RecordPaymentRequest { PaymentMethod = method, Note = note, BranchId = branchId }));

        /// <summary>The receipt of a payment already recorded, to print it again.</summary>
        public Task<ApiResult<CreditReceiptDto>> GetReceiptAsync(int creditPaymentId) =>
            ApiCall.SendAsync<CreditReceiptDto>(
                () => _http.GetAsync($"api/credit/payments/{creditPaymentId}/receipt"));
    }
}
