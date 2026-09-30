using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Who a campaign goes to (draft: right now) or went to (sent: the saved list), with each
    /// customer's personalised message, so staff can copy it into SMS or Facebook. For a campaign the app
    /// emailed, each recipient's result is shown instead of the mobile number (failures first, with the reason).
    /// </summary>
    public class CampaignRecipientsForm : Form
    {
        public CampaignRecipientsForm(CampaignDto campaign, List<CampaignRecipientDto> recipients)
        {
            Text = $"Recipients - {campaign.Name}";
            Icon = Branding.AppIcon;
            ClientSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = FloraTheme.SoftBackground;
            Font = FloraTheme.Regular(9F);
            Padding = new Padding(16, 8, 16, 16);
            MinimizeBox = false;

            // Emailed by the app: a RESULT column, and the failures first.
            bool emailed = campaign.Emailed;

            var grid = emailed
                ? PageKit.Grid(("CUSTOMER", 17), ("EMAIL", 20), ("RESULT", 28), ("MESSAGE", 35))
                : PageKit.Grid(("CUSTOMER", 20), ("MOBILE", 14), ("EMAIL", 20), ("MESSAGE", 46));

            grid.RowTemplate.Height = 52;
            grid.Columns[emailed ? 2 : 3].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.Columns[3].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.ReadOnly = true;

            if (emailed)
                recipients = recipients.OrderBy(r => r.DeliveryStatus == DeliveryStatus.Failed ? 0 : 1).ToList();

            foreach (var r in recipients)
            {
                string email = string.IsNullOrWhiteSpace(r.Email) ? FloraTheme.Dash : r.Email;

                if (!emailed)
                {
                    grid.Rows.Add(
                        r.CustomerName,
                        string.IsNullOrWhiteSpace(r.ContactNumber) ? FloraTheme.Dash : r.ContactNumber,
                        email,
                        r.PersonalizedMessage);
                    continue;
                }

                string result = r.DeliveryStatus switch
                {
                    DeliveryStatus.Sent => "Sent",
                    DeliveryStatus.Failed => "Failed: " + r.Error,
                    _ => "Waiting to be sent"
                };

                int i = grid.Rows.Add(r.CustomerName, email, result, r.PersonalizedMessage);

                grid.Rows[i].Cells[2].Style.ForeColor = r.DeliveryStatus switch
                {
                    DeliveryStatus.Sent => FloraTheme.Success,
                    DeliveryStatus.Failed => FloraTheme.Danger,
                    _ => FloraTheme.TextMuted
                };
            }
            grid.ClearSelection();

            int failed = recipients.Count(r => r.DeliveryStatus == DeliveryStatus.Failed);

            string caption =
                campaign.Status == CampaignStatus.Draft ? $"WOULD REACH {recipients.Count:N0} CUSTOMERS NOW"
                : !emailed ? $"SENT TO {recipients.Count:N0} CUSTOMERS"
                : campaign.Status == CampaignStatus.Sending ? $"SENDING TO {recipients.Count:N0} CUSTOMERS..."
                : $"SENT TO {recipients.Count - failed:N0} OF {recipients.Count:N0} CUSTOMERS, {failed:N0} FAILED";

            Controls.Add(PageKit.Card(caption, grid));
            Controls.Add(PageKit.Header(campaign.Name,
                $"{campaign.Channel}  {FloraTheme.Bullet}  {campaign.AudienceLabel}  {FloraTheme.Bullet}  {campaign.Status}"));
        }
    }
}
