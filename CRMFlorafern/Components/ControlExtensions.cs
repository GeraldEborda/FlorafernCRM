using System.Windows.Forms;

namespace CRMFlorafern.Components
{
    internal static class ControlExtensions
    {
        /// <summary>
        /// True once the control is disposed or being disposed. MainForm disposes the open screen when the user
        /// switches menus, possibly while one of its API calls is still running; check this after every await
        /// before touching the screen's controls (and before showing a MessageBox owned by it).
        /// </summary>
        public static bool IsGone(this Control control) => control.IsDisposed || control.Disposing;
    }
}
