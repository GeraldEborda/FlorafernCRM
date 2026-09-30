using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Super Admin calls: shops, subscriptions and the cross-shop analytics.</summary>
    public class AdminService
    {
        private readonly HttpClient _http;

        public AdminService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<TenantListItemDto>>> GetShopsAsync() =>
            ApiCall.SendAsync<List<TenantListItemDto>>(
                () => _http.GetAsync("api/admin/tenants"));

        public Task<ApiResult<TenantListItemDto>> CreateShopAsync(CreateTenantRequest request) =>
            ApiCall.SendAsync<TenantListItemDto>(
                () => _http.PostAsJsonAsync("api/admin/tenants", request));

        public Task<ApiResult<object>> UpdateShopAsync(int tenantId, UpdateTenantRequest request) =>
            ApiCall.SendAsync<object>(
                () => _http.PutAsJsonAsync($"api/admin/tenants/{tenantId}", request));

        public Task<ApiResult<object>> SetShopActiveAsync(int tenantId, bool isActive) =>
            ApiCall.SendAsync<object>(
                () => _http.PutAsJsonAsync($"api/admin/tenants/{tenantId}/status", new SetTenantStatusRequest { IsActive = isActive }));

        /// <summary>Sets a new password for the shop's Owner (they must change it at the next sign-in).</summary>
        public Task<ApiResult<OwnerPasswordResetDto>> ResetOwnerPasswordAsync(int tenantId, string newPassword) =>
            ApiCall.SendAsync<OwnerPasswordResetDto>(
                () => _http.PostAsJsonAsync($"api/admin/tenants/{tenantId}/owner/reset-password",
                    new ResetPasswordRequest { NewPassword = newPassword }));

        /// <summary>tenantId null = every shop's subscriptions.</summary>
        public Task<ApiResult<List<SubscriptionDto>>> GetSubscriptionsAsync(int? tenantId = null) =>
            ApiCall.SendAsync<List<SubscriptionDto>>(
                () => _http.GetAsync("api/admin/subscriptions" + (tenantId is int id ? $"?tenantId={id}" : "")));

        public Task<ApiResult<SubscriptionDto>> ChangePlanAsync(int tenantId, ChangePlanRequest request) =>
            ApiCall.SendAsync<SubscriptionDto>(
                () => _http.PostAsJsonAsync($"api/admin/tenants/{tenantId}/plan", request));

        public Task<ApiResult<SubscriptionDto>> CancelSubscriptionAsync(int subscriptionId) =>
            ApiCall.SendAsync<SubscriptionDto>(
                () => _http.PutAsync($"api/admin/subscriptions/{subscriptionId}/cancel", null));

        public Task<ApiResult<PlatformBiDto>> GetPlatformBiAsync() =>
            ApiCall.SendAsync<PlatformBiDto>(
                () => _http.GetAsync("api/admin/bi"));

        /// <summary>A Platform Report: shops-and-plans, subscription-revenue, expiring-subscriptions, sales-per-shop.</summary>
        public Task<ApiResult<ReportResultDto>> GetPlatformReportAsync(string key, DateTime from, DateTime to) =>
            ApiCall.SendAsync<ReportResultDto>(
                () => _http.GetAsync($"api/admin/reports/{key}?{Period(from, to)}"));

        /// <summary>Tells the API the report was saved as PDF, for the audit log.</summary>
        public Task<ApiResult<object>> LogPlatformReportExportedAsync(string key, DateTime from, DateTime to) =>
            ApiCall.SendAsync<object>(
                () => _http.PostAsync($"api/admin/reports/{key}/exported?{Period(from, to)}", null));

        private static string Period(DateTime from, DateTime to) =>
            $"from={from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}&to={to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}";

        /// <summary>The signed-in Owner's own plan and history.</summary>
        public Task<ApiResult<ShopSubscriptionDto>> GetMySubscriptionAsync() =>
            ApiCall.SendAsync<ShopSubscriptionDto>(
                () => _http.GetAsync("api/subscription"));
    }
}
