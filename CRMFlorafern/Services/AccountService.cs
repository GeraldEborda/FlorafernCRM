using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Account (profile / password / terms) API calls. Place in: CRMFlorafern.winforms/Services/AccountService.cs</summary>
    public class AccountService
    {
        private readonly HttpClient _http;

        public AccountService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<ProfileDto>> GetProfileAsync() =>
            ApiCall.SendAsync<ProfileDto>(
                () => _http.GetAsync("api/account/me"));

        public Task<ApiResult<ProfileDto>> UpdateProfileAsync(UpdateProfileRequest request) =>
            ApiCall.SendAsync<ProfileDto>(
                () => _http.PutAsJsonAsync("api/account/profile", request));

        public Task<ApiResult<object>> ChangePasswordAsync(ChangePasswordRequest request) =>
            ApiCall.SendAsync<object>(
                () => _http.PostAsJsonAsync("api/account/change-password", request));

        public Task<ApiResult<TermsDto>> GetTermsAsync() =>
            ApiCall.SendAsync<TermsDto>(
                () => _http.GetAsync("api/account/terms"));

        public Task<ApiResult<TermsDto>> AgreeToTermsAsync() =>
            ApiCall.SendAsync<TermsDto>(
                () => _http.PostAsync("api/account/agree-terms", null));
    }
}
