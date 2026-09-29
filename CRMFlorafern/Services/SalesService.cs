using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Sales + product API calls. Place in: CRMFlorafern.winforms/Services/SalesService.cs</summary>
    public class SalesService
    {
        private readonly HttpClient _http;

        public SalesService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        /// <summary>Sales matching the filters (dates, status, branch, search); null = all the user may see.</summary>
        public Task<ApiResult<List<SaleListItemDto>>> GetAllAsync(SalesFilter? filter = null) =>
            ApiCall.SendAsync<List<SaleListItemDto>>(
                () => _http.GetAsync("api/sales?" + (filter?.ToQueryString() ?? string.Empty)));

        /// <summary>One page of the filtered sales, with totals over all matching sales.</summary>
        public Task<ApiResult<SalesPageDto>> GetPageAsync(
            SalesFilter filter, int page, int pageSize = PagedResult<SaleListItemDto>.DefaultPageSize) =>
            ApiCall.SendAsync<SalesPageDto>(
                () => _http.GetAsync($"api/sales/page?page={page}&pageSize={pageSize}&" + filter.ToQueryString()));

        public Task<ApiResult<List<ProductDto>>> GetProductsAsync() =>
            ApiCall.SendAsync<List<ProductDto>>(
                () => _http.GetAsync("api/products"));

        public Task<ApiResult<SaleReceiptDto>> CreateAsync(CreateSaleRequest request) =>
            ApiCall.SendAsync<SaleReceiptDto>(
                () => _http.PostAsJsonAsync("api/sales", request));

        /// <summary>Voids a sale (Owner/Manager): reverses its points and unpaid balance; it stays listed as Voided.</summary>
        public Task<ApiResult<SaleListItemDto>> VoidAsync(int id, string reason) =>
            ApiCall.SendAsync<SaleListItemDto>(
                () => _http.PostAsJsonAsync($"api/sales/{id}/void", new VoidSaleRequest { Reason = reason }));
    }
}
