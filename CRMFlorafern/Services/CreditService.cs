using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Credit &amp; Balances API calls. Place in: CRMFlorafern.winforms/Services/CreditService.cs</summary>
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

        public Task<ApiResult<CreditHistoryItemDto>> PayAsync(int customerId, decimal amount, string? note) =>
            ApiCall.SendAsync<CreditHistoryItemDto>(
                () => _http.PostAsJsonAsync(
                    $"api/credit/{customerId}/pay",
                    new RecordPaymentRequest { Amount = amount, Note = note }));

        public Task<ApiResult<CreditHistoryItemDto>> SettleAsync(int customerId, string? note) =>
            ApiCall.SendAsync<CreditHistoryItemDto>(
                () => _http.PostAsJsonAsync(
                    $"api/credit/{customerId}/settle",
                    new RecordPaymentRequest { Note = note }));
    }
}
