using System;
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

        public async Task<LoginResponse?> LoginAsync(
            string username,
            string password)
        {
            var response = await _http.PostAsJsonAsync(
                "api/auth/login",
                new
                {
                    username,
                    password
                });

            if (!response.IsSuccessStatusCode)
                return null;

            return await response.Content
                .ReadFromJsonAsync<LoginResponse>();
        }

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
    }
}