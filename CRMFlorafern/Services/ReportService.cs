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

        public Task<ApiResult<ReportResultDto>> GetAsync(string key, DateTime from, DateTime to)
        {
            string f = from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string t = to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            return ApiCall.SendAsync<ReportResultDto>(
                () => _http.GetAsync($"api/reports/{key}?from={f}&to={t}"));
        }
    }
}
