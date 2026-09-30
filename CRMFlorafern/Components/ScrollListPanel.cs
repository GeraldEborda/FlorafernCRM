#pragma warning disable WFO1000 // custom controls are created in code, not in the designer
using System.Drawing;
using System.Windows.Forms;

namespace CRMFlorafern.Components
{
    /// <summary>
    /// Vertically scrolling list area for a card (rows added in code, e.g. ListRow).
    /// Content should be laid out to <see cref="ContentWidth"/> so nothing sits under the vertical
    /// scrollbar and no horizontal scrollbar appears. Hovering the list gives it focus so the mouse
    /// wheel scrolls it even when Windows sends wheel input to the focused control.
    /// </summary>
    public sealed class ScrollListPanel : Panel
    {
        public ScrollListPanel()
        {
            SetStyle(ControlStyles.Selectable, true);
            TabStop = false;
            AutoScroll = true;

            // Vertical only: turn the horizontal bar off before re-enabling AutoScroll.
            AutoScroll = false;
            HorizontalScroll.Enabled = false;
            HorizontalScroll.Visible = false;
            HorizontalScroll.Maximum = 0;
            AutoScroll = true;
        }

        /// <summary>Width rows should use: the client width minus room for the vertical scrollbar, even before it shows.</summary>
        public int ContentWidth =>
            ClientSize.Width - (VerticalScroll.Visible ? 0 : SystemInformation.VerticalScrollBarWidth);

        /// <summary>Top of the content in client coordinates (negative once scrolled). Add to row offsets when placing rows.</summary>
        public int ContentTop => AutoScrollPosition.Y;

        public void ScrollToTop() => AutoScrollPosition = Point.Empty;

        protected override void OnControlAdded(ControlEventArgs e)
        {
            base.OnControlAdded(e);
            if (e.Control != null)
                e.Control.MouseEnter += Child_MouseEnter;
        }

        protected override void OnControlRemoved(ControlEventArgs e)
        {
            if (e.Control != null)
                e.Control.MouseEnter -= Child_MouseEnter;
            base.OnControlRemoved(e);
        }

        protected override void OnMouseEnter(System.EventArgs e)
        {
            base.OnMouseEnter(e);
            TakeWheelFocus();
        }

        private void Child_MouseEnter(object? sender, System.EventArgs e) => TakeWheelFocus();

        /// <summary>Take focus for the wheel, but never from a text field the user is typing in or while another window is active.</summary>
        private void TakeWheelFocus()
        {
            if (Focused || !CanFocus || Form.ActiveForm == null || Form.ActiveForm != TopLevelControl)
                return;

            Control? active = Form.ActiveForm;
            while (active is ContainerControl cc && cc.ActiveControl != null)
                active = cc.ActiveControl;

            if (active is TextBoxBase or ComboBox or NumericUpDown or DateTimePicker)
                return;

            Focus();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            base.OnMouseDown(e);
        }
    }
}
