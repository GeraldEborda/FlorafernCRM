using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using CRMFlorafern.domain.Dtos;
using CRMFlorafern.Theme;

namespace CRMFlorafern
{
    /// <summary>
    /// Who a campaign goes to (draft: right now) or went to (sent: the saved list), with each
    /// customer's personalised message, so staff can copy it into SMS, email or Facebook.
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

            var grid = PageKit.Grid(("CUSTOMER", 20), ("MOBILE", 14), ("EMAIL", 20), ("MESSAGE", 46));
            grid.RowTemplate.Height = 52;
            grid.Columns[3].DefaultCellStyle.WrapMode = DataGridViewTriState.True;
            grid.ReadOnly = true;

            foreach (var r in recipients)
            {
                grid.Rows.Add(
                    r.CustomerName,
                    string.IsNullOrWhiteSpace(r.ContactNumber) ? FloraTheme.Dash : r.ContactNumber,
                    string.IsNullOrWhiteSpace(r.Email) ? FloraTheme.Dash : r.Email,
                    r.PersonalizedMessage);
            }
            grid.ClearSelection();

            string caption = campaign.Status == "Sent"
                ? $"SENT TO {recipients.Count:N0} CUSTOMERS"
                : $"WOULD REACH {recipients.Count:N0} CUSTOMERS NOW";

            Controls.Add(PageKit.Card(caption, grid));
            Controls.Add(PageKit.Header(campaign.Name,
                $"{campaign.Channel}  {FloraTheme.Bullet}  {campaign.AudienceLabel}  {FloraTheme.Bullet}  {campaign.Status}"));
        }
    }
}
