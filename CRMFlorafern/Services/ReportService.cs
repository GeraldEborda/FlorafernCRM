using System;
using System.Globalization;
using System.Net.Http;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Report API call. Place in: CRMFlorafern.winforms/Services/ReportService.cs</summary>
    public class ReportService
    {
        private readonly HttpClient _http;

        public ReportService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        /// <summary>branchId: report on one branch's sales (Enterprise), or null for the whole shop.</summary>
        public Task<ApiResult<ReportResultDto>> GetAsync(string key, DateTime from, DateTime to, int? branchId = null)
        {
            string f = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string t = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string branch = branchId is int b ? $"&branchId={b}" : string.Empty;

            return ApiCall.SendAsync<ReportResultDto>(
                () => _http.GetAsync($"api/reports/{key}?from={f}&to={t}{branch}"));
        }
    }
}
