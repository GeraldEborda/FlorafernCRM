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

            var api = new Services.ApiClient("https://localhost:7044/");

            // Sign in -> agree to Terms (first time only) -> use the app -> (Sign Out) -> sign in again.
            // Closing the window with the X exits the application.
            while (true)
            {
                using var login = new Forms.LoginForm(api);

                if (login.ShowDialog() != DialogResult.OK || login.Session is null)
                    return;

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
