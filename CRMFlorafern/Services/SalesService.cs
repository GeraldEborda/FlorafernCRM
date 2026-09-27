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

        /// <summary>branchId: one branch (Enterprise), or null for every branch the user may see.</summary>
        public Task<ApiResult<List<SaleListItemDto>>> GetAllAsync(int? branchId = null) =>
            ApiCall.SendAsync<List<SaleListItemDto>>(
                () => _http.GetAsync("api/sales" + (branchId is int b ? $"?branchId={b}" : "")));

        public Task<ApiResult<List<ProductDto>>> GetProductsAsync() =>
            ApiCall.SendAsync<List<ProductDto>>(
                () => _http.GetAsync("api/products"));

        public Task<ApiResult<SaleReceiptDto>> CreateAsync(CreateSaleRequest request) =>
            ApiCall.SendAsync<SaleReceiptDto>(
                () => _http.PostAsJsonAsync("api/sales", request));
    }
}
