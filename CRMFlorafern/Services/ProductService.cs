using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>The shop's product catalog (Products screen).</summary>
    public class ProductService
    {
        private readonly HttpClient _http;

        public ProductService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<ProductDto>>> GetAllAsync() =>
            ApiCall.SendAsync<List<ProductDto>>(
                () => _http.GetAsync("api/products"));

        public Task<ApiResult<ProductDto>> CreateAsync(SaveProductRequest request) =>
            ApiCall.SendAsync<ProductDto>(
                () => _http.PostAsJsonAsync("api/products", request));

        public Task<ApiResult<ProductDto>> UpdateAsync(int productId, SaveProductRequest request) =>
            ApiCall.SendAsync<ProductDto>(
                () => _http.PutAsJsonAsync($"api/products/{productId}", request));

        public Task<ApiResult<ProductDto>> SetActiveAsync(int productId, bool isActive) =>
            ApiCall.SendAsync<ProductDto>(
                () => _http.PutAsJsonAsync($"api/products/{productId}/status", new SetProductStatusRequest { IsActive = isActive }));
    }
}
