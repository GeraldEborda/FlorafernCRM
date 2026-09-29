namespace CRMFlorafern.domain.Messaging;

/// <summary>
/// Placeholders in customer-facing messages (campaigns, BI retention templates, occasion reminders):
///
///   {FirstName}  the customer's first name
///   {ShopName}   the name of the shop sending it (each shop signs its own messages)
///
/// Fill replaces the placeholders it is given a value for and leaves the others, so a template can get
/// the shop name first and each customer's first name later.
/// </summary>
public static class MessageTemplate
{
    public const string FirstName = "{FirstName}";
    public const string ShopName = "{ShopName}";

    public static string Fill(string template, string? firstName = null, string? shopName = null)
    {
        string text = template ?? string.Empty;

        if (firstName != null)
            text = text.Replace(FirstName, firstName);

        if (shopName != null)
            text = text.Replace(ShopName, shopName);

        return text;
    }
}
