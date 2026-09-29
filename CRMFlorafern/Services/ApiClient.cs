using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace CRMFlorafern.Services
{
    public class ApiClient
    {
        private readonly HttpClient _http;

        public ApiClient(string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(baseUrl))
                throw new ArgumentException(
                    "API base URL is required.",
                    nameof(baseUrl));

            _http = new HttpClient
            {
                BaseAddress = new Uri(baseUrl)
            };

            _http.DefaultRequestHeaders.Accept.Clear();

            _http.DefaultRequestHeaders.Accept.Add(
                new MediaTypeWithQualityHeaderValue("application/json"));
        }

        /// <summary>
        /// Signs in. On failure Message says why: wrong username/password, the shop is deactivated,
        /// its subscription has expired, or the API cannot be reached.
        /// </summary>
        public async Task<ApiResult<LoginResponse>> LoginAsync(
            string username,
            string password)
        {
            var result = await ApiCall.SendAsync<LoginResponse>(
                () => _http.PostAsJsonAsync(
                    "api/auth/login",
                    new
                    {
                        username,
                        password
                    }));

            // For sign-in, 401 means wrong credentials, not an expired session.
            if (result.StatusCode == HttpStatusCode.Unauthorized)
                result.Message = "Invalid username or password.";

            return result;
        }

        /// <summary>The signed-in user and their shop's current plan and features (api/auth/me).</summary>
        public Task<ApiResult<LoginResponse>> GetMeAsync() =>
            ApiCall.SendAsync<LoginResponse>(() => _http.GetAsync("api/auth/me"));

        public void SetToken(string token)
        {
            if (_http.DefaultRequestHeaders.Contains("X-Session-Token"))
            {
                _http.DefaultRequestHeaders.Remove(
                    "X-Session-Token");
            }

            _http.DefaultRequestHeaders.Add(
                "X-Session-Token",
                token);
        }

        public HttpClient HttpClient => _http;
    }

    public class LoginResponse
    {
        public int UserId { get; set; }

        public string FullName { get; set; } = string.Empty;

        public string Username { get; set; } = string.Empty;

        public string Role { get; set; } = string.Empty;

        public string Token { get; set; } = string.Empty;

        // The user's shop - null/empty for the SuperAdmin.
        public int? TenantId { get; set; }

        public string? TenantName { get; set; }

        /// <summary>"Micro", "Small" or "Enterprise".</summary>
        public string? Tier { get; set; }

        public int? BranchId { get; set; }

        public string? BranchName { get; set; }

        public bool IsBranchRestricted { get; set; }

        /// <summary>Feature names the shop's plan includes, e.g. "BusinessIntelligence".</summary>
        public List<string> Features { get; set; } = new();

        /// <summary>A seeded account: the password must be changed before the main window opens.</summary>
        public bool MustChangePassword { get; set; }
    }
}