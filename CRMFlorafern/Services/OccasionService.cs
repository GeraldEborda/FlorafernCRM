using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Occasions &amp; reminders API calls. Place in: CRMFlorafern.winforms/Services/OccasionService.cs</summary>
    public class OccasionService
    {
        private readonly HttpClient _http;

        public OccasionService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<OccasionReminderDto>>> GetAllAsync() =>
            ApiCall.SendAsync<List<OccasionReminderDto>>(
                () => _http.GetAsync("api/occasions"));

        public Task<ApiResult<NotificationDto>> SendReminderAsync(int occasionId, string message) =>
            ApiCall.SendAsync<NotificationDto>(
                () => _http.PostAsJsonAsync(
                    $"api/occasions/{occasionId}/reminder",
                    new SendReminderRequest { Message = message }));
    }
}
