using System;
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

                // NEW: block on Terms & Conditions if this account has not agreed yet.
                using (var terms = new TermsForm(api, blockingMode: true))
                {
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
    }
}
