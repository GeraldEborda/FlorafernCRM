using System.Collections.Generic;
using System.Net.Http;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Notification API calls. Place in: CRMFlorafern.winforms/Services/NotificationService.cs</summary>
    public class NotificationService
    {
        private readonly HttpClient _http;

        public NotificationService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<NotificationDto>>> GetAllAsync() =>
            ApiCall.SendAsync<List<NotificationDto>>(
                () => _http.GetAsync("api/notifications"));

        public Task<ApiResult<object>> MarkReadAsync(int id) =>
            ApiCall.SendAsync<object>(
                () => _http.PostAsync($"api/notifications/{id}/read", null));

        public Task<ApiResult<object>> MarkAllReadAsync() =>
            ApiCall.SendAsync<object>(
                () => _http.PostAsync("api/notifications/mark-all-read", null));

        public Task<ApiResult<object>> SendPendingAsync() =>
            ApiCall.SendAsync<object>(
                () => _http.PostAsync("api/notifications/send-pending", null));
    }
}
