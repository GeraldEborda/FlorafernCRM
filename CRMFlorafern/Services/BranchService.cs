using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Branches and staff-to-branch assignment (Enterprise shops only).</summary>
    public class BranchService
    {
        private readonly HttpClient _http;

        public BranchService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<BranchDto>>> GetAllAsync() =>
            ApiCall.SendAsync<List<BranchDto>>(
                () => _http.GetAsync("api/branches"));

        public Task<ApiResult<BranchDto>> CreateAsync(SaveBranchRequest request) =>
            ApiCall.SendAsync<BranchDto>(
                () => _http.PostAsJsonAsync("api/branches", request));

        public Task<ApiResult<BranchDto>> UpdateAsync(int branchId, SaveBranchRequest request) =>
            ApiCall.SendAsync<BranchDto>(
                () => _http.PutAsJsonAsync($"api/branches/{branchId}", request));

        public Task<ApiResult<BranchDto>> SetActiveAsync(int branchId, bool isActive) =>
            ApiCall.SendAsync<BranchDto>(
                () => _http.PutAsJsonAsync($"api/branches/{branchId}/status", new SetBranchStatusRequest { IsActive = isActive }));

        public Task<ApiResult<List<StaffBranchDto>>> GetStaffAsync() =>
            ApiCall.SendAsync<List<StaffBranchDto>>(
                () => _http.GetAsync("api/branches/staff"));

        /// <summary>branchId null = the staff member works across all branches.</summary>
        public Task<ApiResult<StaffBranchDto>> AssignStaffAsync(int userId, int? branchId) =>
            ApiCall.SendAsync<StaffBranchDto>(
                () => _http.PutAsJsonAsync($"api/branches/staff/{userId}", new AssignBranchRequest { BranchId = branchId }));
    }
}
