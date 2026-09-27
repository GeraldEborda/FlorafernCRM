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

        /// <summary>One page (newest first) of the entries matching the filters.</summary>
        public Task<ApiResult<PagedResult<AuditLogDto>>> GetPageAsync(
            DateTime from, DateTime to, string? action, string? search, int? tenantId,
            int page, int pageSize = PagedResult<AuditLogDto>.DefaultPageSize)
        {
            var query = new List<string>
            {
                "from=" + from.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "to=" + to.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                "page=" + page,
                "pageSize=" + pageSize
            };

            if (!string.IsNullOrWhiteSpace(action)) query.Add("action=" + Uri.EscapeDataString(action));
            if (!string.IsNullOrWhiteSpace(search)) query.Add("search=" + Uri.EscapeDataString(search.Trim()));
            if (tenantId is int t) query.Add("tenantId=" + t);

            return ApiCall.SendAsync<PagedResult<AuditLogDto>>(
                () => _http.GetAsync("api/audit-logs/page?" + string.Join("&", query)));
        }
    }
}
