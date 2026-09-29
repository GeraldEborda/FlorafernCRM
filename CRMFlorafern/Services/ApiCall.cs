using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace CRMFlorafern.Services
{
    public class ApiResult
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;

        /// <summary>The HTTP status of a failed call; null when the API could not be reached.</summary>
        public HttpStatusCode? StatusCode { get; set; }

        /// <summary>The raw body of a failed call, for answers that carry more than a message (e.g. a 409).</summary>
        public string? ErrorBody { get; set; }
    }

    public class ApiResult<T> : ApiResult
    {
        public T? Data { get; set; }
    }

    /// <summary>
    /// One place that sends a request to the API and turns the answer (or the error)
    /// into an ApiResult. Every service (customers, dashboard, sales...) uses it.
    /// </summary>
    public static class ApiCall
    {
        private static int _sessionEndedRaised;

        /// <summary>
        /// Raised once, on the first 401 while someone listens (MainForm): the session expired, the API
        /// restarted, or the password was changed/reset elsewhere. Call ResetSessionEnded for a new session.
        /// </summary>
        public static event EventHandler? SessionEnded;

        /// <summary>Arms SessionEnded again (a new sign-in).</summary>
        public static void ResetSessionEnded() => Interlocked.Exchange(ref _sessionEndedRaised, 0);

        /// <summary>
        /// Raised when a call is refused because the shop's plan does not include the feature (a 403 from
        /// RequireFeature). The plan may have changed since sign-in, so MainForm reloads it. The call itself
        /// still returns its normal error.
        /// </summary>
        public static event EventHandler? PlanLocked;

        public static async Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> call)
        {
            try
            {
                using HttpResponseMessage response = await call();

                if (response.StatusCode == HttpStatusCode.Unauthorized && SessionEnded is EventHandler handler)
                {
                    // The app is going back to the sign-in screen. Raise the event once, and never complete
                    // this call, so the screen that made it does not show its own "session expired" error on
                    // top (several screens can fail at once). The forms that are waiting are being closed.
                    if (Interlocked.Exchange(ref _sessionEndedRaised, 1) == 0)
                        handler(null, EventArgs.Empty);

                    return await new TaskCompletionSource<ApiResult<T>>().Task;
                }

                if (response.StatusCode == HttpStatusCode.Forbidden && PlanLocked is EventHandler planLocked)
                {
                    // RequireFeature's answer names the missing feature; other 403s (roles, expired shop) do not.
                    string body = await response.Content.ReadAsStringAsync();
                    if (body.Contains("\"feature\"", StringComparison.Ordinal))
                        planLocked(null, EventArgs.Empty);
                }

                if (!response.IsSuccessStatusCode)
                {
                    string body = await response.Content.ReadAsStringAsync();

                    return new ApiResult<T>
                    {
                        Success = false,
                        Message = ReadError(response, body),
                        StatusCode = response.StatusCode,
                        ErrorBody = body
                    };
                }

                T? data = default;

                // "object" is used for calls that return no body (e.g. a status change).
                if (typeof(T) != typeof(object))
                    data = await response.Content.ReadFromJsonAsync<T>();

                return new ApiResult<T> { Success = true, Data = data };
            }
            catch (HttpRequestException ex)
            {
                return new ApiResult<T>
                {
                    Success = false,
                    Message =
                        "Unable to reach the Florafern CRM API. " +
                        "Please make sure it is running.\n\n" + ex.Message
                };
            }
            catch (TaskCanceledException)
            {
                return new ApiResult<T>
                {
                    Success = false,
                    Message = "The request timed out. Please try again."
                };
            }
            catch (JsonException ex)
            {
                return new ApiResult<T>
                {
                    Success = false,
                    Message = "The server sent a response the app could not read.\n\n" + ex.Message
                };
            }
        }

        private static string ReadError(HttpResponseMessage response, string body)
        {
            if (response.StatusCode == HttpStatusCode.Unauthorized)
                return "Your session has expired. Please sign in again.";

            // 403 bodies explain themselves ("…is not included in your plan", "subscription has expired"),
            // so they fall through to the message below; the generic text is only a fallback.
            if (!string.IsNullOrWhiteSpace(body))
            {
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;

                    if (root.ValueKind == JsonValueKind.Object)
                    {
                        if (root.TryGetProperty("message", out var msg) &&
                            msg.ValueKind == JsonValueKind.String)
                        {
                            return msg.GetString() ?? string.Empty;
                        }

                        if (root.TryGetProperty("errors", out var errors) &&
                            errors.ValueKind == JsonValueKind.Object)
                        {
                            var lines = new List<string>();

                            foreach (var prop in errors.EnumerateObject())
                            {
                                if (prop.Value.ValueKind != JsonValueKind.Array)
                                    continue;

                                foreach (var item in prop.Value.EnumerateArray())
                                {
                                    string? text = item.GetString();
                                    if (!string.IsNullOrWhiteSpace(text))
                                        lines.Add(text);
                                }
                            }

                            if (lines.Count > 0)
                                return string.Join("\n", lines);
                        }

                        if (root.TryGetProperty("title", out var title) &&
                            title.ValueKind == JsonValueKind.String)
                        {
                            return title.GetString() ?? string.Empty;
                        }
                    }
                }
                catch (JsonException)
                {
                    // fall through to the generic message
                }
            }

            if (response.StatusCode == HttpStatusCode.Forbidden)
                return "Your account does not have permission to do that.";

            return $"The server returned {(int)response.StatusCode} {response.ReasonPhrase}.";
        }
    }
}
