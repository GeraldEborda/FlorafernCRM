using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>
    /// All customer API calls. Uses the HttpClient inside your ApiClient, so the
    /// X-Session-Token header set at login is sent automatically.
    /// Place in: CRMFlorafern.winforms/Services/CustomerService.cs  (replaces the previous version)
    /// </summary>
    public class CustomerService
    {
        private readonly HttpClient _http;

        public CustomerService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        /// <summary>Customers matching the filters; no filter = every customer (used by pickers).</summary>
        public Task<ApiResult<List<CustomerListItemDto>>> GetAllAsync(CustomerFilter? filter = null) =>
            ApiCall.SendAsync<List<CustomerListItemDto>>(
                () => _http.GetAsync("api/customers?" + (filter?.ToQueryString() ?? string.Empty)));

        /// <summary>One page of the filtered customer list. focusId: return the page that contains that customer.</summary>
        public Task<ApiResult<PagedResult<CustomerListItemDto>>> GetPageAsync(
            CustomerFilter filter, int page, int? focusId = null, int pageSize = PagedResult<CustomerListItemDto>.DefaultPageSize) =>
            ApiCall.SendAsync<PagedResult<CustomerListItemDto>>(
                () => _http.GetAsync($"api/customers/page?page={page}&pageSize={pageSize}" +
                                     (focusId is int id ? $"&focusId={id}" : "") + "&" + filter.ToQueryString()));

        public Task<ApiResult<CustomerDetailDto>> GetAsync(int id) =>
            ApiCall.SendAsync<CustomerDetailDto>(
                () => _http.GetAsync($"api/customers/{id}"));

        public Task<ApiResult<CustomerDetailDto>> CreateAsync(CustomerSaveRequest request) =>
            ApiCall.SendAsync<CustomerDetailDto>(
                () => _http.PostAsJsonAsync("api/customers", request));

        public Task<ApiResult<CustomerDetailDto>> UpdateAsync(int id, CustomerSaveRequest request) =>
            ApiCall.SendAsync<CustomerDetailDto>(
                () => _http.PutAsJsonAsync($"api/customers/{id}", request));

        public Task<ApiResult<object>> DeleteAsync(int id) =>
            ApiCall.SendAsync<object>(
                () => _http.DeleteAsync($"api/customers/{id}"));

        public Task<ApiResult<object>> SetStatusAsync(int id, bool isActive) =>
            ApiCall.SendAsync<object>(
                () => _http.PutAsJsonAsync(
                    $"api/customers/{id}/status",
                    new SetCustomerStatusRequest { IsActive = isActive }));
    }
}
