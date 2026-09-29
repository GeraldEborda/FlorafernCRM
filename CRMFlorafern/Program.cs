using System;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CRMFlorafern
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();

            // The API address comes from appsettings.json (copied next to the .exe).
            var api = new Services.ApiClient(Services.AppSettings.LoadApiBaseUrl());

            // Sign in -> change a seeded password (first time only) -> agree to Terms (first time only)
            // -> use the app -> (Sign Out) -> sign in again.
            // Closing the window with the X exits the application.
            while (true)
            {
                using var login = new Forms.LoginForm(api);

                if (login.ShowDialog() != DialogResult.OK || login.Session is null)
                    return;

                // A seeded account (known password): choose a new one first, or go back to sign-in.
                if (login.Session.MustChangePassword)
                {
                    using var change = new SettingsForm(api, login.Session, passwordChangeRequired: true);

                    if (change.ShowDialog() != DialogResult.OK)
                    {
                        SignOut(api);
                        continue;
                    }

                    login.Session.MustChangePassword = false;
                }

                // Block on Terms & Conditions only if this account has not agreed to the current version yet.
                if (!HasAgreedToTerms(api))
                {
                    using var terms = new TermsForm(api, blockingMode: true);

                    if (terms.ShowDialog() != DialogResult.OK)
                    {
                        // Either they clicked Sign Out, or they closed the window - either way,
                        // go back to the login screen rather than opening MainForm.
                        continue;
                    }
                }

                using var main = new Forms.MainForm(api, login.Session);

                Application.Run(main);

                if (!main.SignedOut)
                    return;
            }
        }

        /// <summary>Ends the session on the API (best effort, e.g. when the password change was cancelled).</summary>
        private static void SignOut(Services.ApiClient api)
        {
            try
            {
                Task.Run(() => api.HttpClient.PostAsync("api/auth/logout", null)).GetAwaiter().GetResult();
            }
            catch (System.Net.Http.HttpRequestException)
            {
                // API not reachable: the token ends when the API restarts or after the idle timeout.
            }
        }

        /// <summary>
        /// True when the signed-in account already agreed to the current Terms version.
        /// If the check fails, returns false so the Terms screen is shown (it reports the error itself).
        /// </summary>
        private static bool HasAgreedToTerms(Services.ApiClient api)
        {
            // Task.Run: the call runs without the WinForms SynchronizationContext,
            // so waiting for it here on the UI thread cannot deadlock.
            var result = Task.Run(() => new Services.AccountService(api).GetTermsAsync())
                .GetAwaiter()
                .GetResult();

            return result.Success && result.Data?.TermsAgreed == true;
        }
    }
}
