using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Staff accounts of the signed-in shop (Users screen).</summary>
    public class UserService
    {
        private readonly HttpClient _http;

        public UserService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<StaffUserDto>>> GetAllAsync() =>
            ApiCall.SendAsync<List<StaffUserDto>>(
                () => _http.GetAsync("api/users"));

        public Task<ApiResult<StaffUserDto>> CreateAsync(CreateStaffRequest request) =>
            ApiCall.SendAsync<StaffUserDto>(
                () => _http.PostAsJsonAsync("api/users", request));

        public Task<ApiResult<StaffUserDto>> UpdateAsync(int userId, UpdateStaffRequest request) =>
            ApiCall.SendAsync<StaffUserDto>(
                () => _http.PutAsJsonAsync($"api/users/{userId}", request));

        public Task<ApiResult<StaffUserDto>> SetActiveAsync(int userId, bool isActive) =>
            ApiCall.SendAsync<StaffUserDto>(
                () => _http.PutAsJsonAsync($"api/users/{userId}/status", new SetUserStatusRequest { IsActive = isActive }));

        public Task<ApiResult<object>> ResetPasswordAsync(int userId, string newPassword) =>
            ApiCall.SendAsync<object>(
                () => _http.PutAsJsonAsync($"api/users/{userId}/password", new ResetPasswordRequest { NewPassword = newPassword }));
    }
}
