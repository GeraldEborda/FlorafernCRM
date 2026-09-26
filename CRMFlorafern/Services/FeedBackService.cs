using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Feedback &amp; Inquiries API calls. Place in: CRMFlorafern.winforms/Services/FeedbackService.cs</summary>
    public class FeedbackService
    {
        private readonly HttpClient _http;

        public FeedbackService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<FeedbackSummaryDto>> GetAllAsync() =>
            ApiCall.SendAsync<FeedbackSummaryDto>(
                () => _http.GetAsync("api/feedback"));

        public Task<ApiResult<FeedbackListItemDto>> CreateAsync(CreateFeedbackRequest request) =>
            ApiCall.SendAsync<FeedbackListItemDto>(
                () => _http.PostAsJsonAsync("api/feedback", request));

        public Task<ApiResult<object>> UpdateStatusAsync(int id, string status, string? resolution) =>
            ApiCall.SendAsync<object>(
                () => _http.PutAsJsonAsync(
                    $"api/feedback/{id}/status",
                    new UpdateFeedbackStatusRequest { Status = status, Resolution = resolution }));
    }
}
