using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Threading.Tasks;
using CRMFlorafern.domain.Dtos;

namespace CRMFlorafern.Services
{
    /// <summary>Reads the audit log (Owner: own shop; Super Admin: all shops).</summary>
    public class AuditService
    {
        private readonly HttpClient _http;

        public AuditService(ApiClient api)
        {
            _http = api.HttpClient;
        }

        public Task<ApiResult<List<AuditLogDto>>> GetAsync(
            DateTime from, DateTime to, string? action, string? search, int? tenantId)
        {
            var query = new List<string>
            {
                "from=" + from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "to=" + to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            };

            if (!string.IsNullOrWhiteSpace(action)) query.Add("action=" + Uri.EscapeDataString(action));
            if (!string.IsNullOrWhiteSpace(search)) query.Add("search=" + Uri.EscapeDataString(search.Trim()));
            if (tenantId is int t) query.Add("tenantId=" + t);

            return ApiCall.SendAsync<List<AuditLogDto>>(
                () => _http.GetAsync("api/audit-logs?" + string.Join("&", query)));
        }
    }
}
