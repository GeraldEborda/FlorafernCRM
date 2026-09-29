using System;
using System.IO;
using System.Text.Json;
using System.Windows.Forms;

namespace CRMFlorafern.Services
{
    /// <summary>
    /// Settings read from appsettings.json next to the .exe. Today only the API address; change it
    /// there to point the app at another server without rebuilding.
    /// </summary>
    internal static class AppSettings
    {
        public const string DefaultApiBaseUrl = "https://localhost:7044/";

        /// <summary>
        /// The "ApiBaseUrl" setting, always ending in "/". Falls back to DefaultApiBaseUrl when the file or
        /// the setting is missing; says so when the file is broken or the address is not a valid URL.
        /// </summary>
        public static string LoadApiBaseUrl()
        {
            string path = Path.Combine(AppContext.BaseDirectory, "appsettings.json");

            if (!File.Exists(path))
                return DefaultApiBaseUrl;

            string? value;

            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(path));
                value = doc.RootElement.TryGetProperty("ApiBaseUrl", out var url) && url.ValueKind == JsonValueKind.String
                    ? url.GetString()
                    : null;
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                return Fallback($"appsettings.json could not be read ({ex.Message}).");
            }

            if (string.IsNullOrWhiteSpace(value))
                return DefaultApiBaseUrl;

            value = value.Trim();

            if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp))
            {
                return Fallback($"ApiBaseUrl in appsettings.json is not a valid web address: \"{value}\".");
            }

            // Without the trailing "/" HttpClient would drop the last path segment of the base address.
            return value.EndsWith('/') ? value : value + "/";
        }

        private static string Fallback(string problem)
        {
            MessageBox.Show(
                $"{problem}\n\nThe app will use {DefaultApiBaseUrl} instead.",
                "Florafern CRM settings",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);

            return DefaultApiBaseUrl;
        }
    }
}
