using System;
using System.Linq;
using CRMFlorafern.domain.Messaging;

namespace CRMFlorafern.domain.Occasions;

/// <summary>
/// The wording of occasion reminders, shared by the API (notifications, the default message it sends)
/// and the app (the message pre-filled in Send Reminder), so both say the same thing.
///
/// An occasion can be the customer's own, or someone else's (PersonAssociated, e.g. a partner's
/// birthday). For someone else's, the text names that person and is written to the customer about them.
/// No pronouns are guessed for that person.
/// </summary>
public static class ReminderText
{
    /// <summary>"birthday", "anniversary", or "special occasion" for any other type.</summary>
    public static string OccasionWord(string? occasionType) =>
        IsType(occasionType, "Birthday") ? "birthday"
        : IsType(occasionType, "Anniversary") ? "anniversary"
        : "special occasion";

    /// <summary>
    /// The person the occasion is for when it is not the customer, otherwise null. An anniversary whose
    /// persons include the customer's first name ("Maria & Juan" for Maria Santos) is the customer's own.
    /// </summary>
    public static string? OtherPerson(string customerName, string? personAssociated, string? occasionType)
    {
        string person = (personAssociated ?? string.Empty).Trim();

        if (person.Length == 0 || string.Equals(person, customerName.Trim(), StringComparison.OrdinalIgnoreCase))
            return null;

        if (IsType(occasionType, "Anniversary"))
        {
            string first = FirstName(customerName);
            bool includesCustomer = person
                .Split(new[] { ' ', '&', ',', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Any(w => string.Equals(w, first, StringComparison.OrdinalIgnoreCase));

            if (includesCustomer)
                return null;
        }

        return person;
    }

    /// <summary>
    /// For notifications: "Maria Santos's birthday on October 12 (5 days away)." or, for someone else's,
    /// "Ana's birthday on October 12 (5 days away), for Maria Santos."
    /// </summary>
    public static string Describe(string customerName, string? personAssociated, string occasionType, DateTime next, string daysText)
    {
        string word = OccasionWord(occasionType);
        string? other = OtherPerson(customerName, personAssociated, occasionType);

        return other != null
            ? $"{other}'s {word} on {next:MMMM d} ({daysText}), for {customerName}."
            : $"{customerName}'s {word} on {next:MMMM d} ({daysText}).";
    }

    /// <summary>
    /// The message sent to the customer (they can edit it before sending), signed by the customer's own
    /// shop (shopName, e.g. "Bloom Corner").
    /// </summary>
    public static string DefaultMessage(string customerName, string? personAssociated, string occasionType, DateTime next, string shopName) =>
        MessageTemplate.Fill(Template(customerName, personAssociated, occasionType, next), FirstName(customerName), shopName);

    /// <summary>The message with the {FirstName} and {ShopName} placeholders (see MessageTemplate).</summary>
    private static string Template(string customerName, string? personAssociated, string occasionType, DateTime next)
    {
        string? other = OtherPerson(customerName, personAssociated, occasionType);

        if (other != null)
        {
            return $"Hi {MessageTemplate.FirstName}! {other}'s {OccasionWord(occasionType)} is coming up on {next:MMM d}. " +
                   $"Make the day special with fresh flowers from {MessageTemplate.ShopName} - order 3 days ahead and we will deliver on the day.";
        }

        if (IsType(occasionType, "Anniversary"))
        {
            return $"Hi {MessageTemplate.FirstName}! Wishing you a happy anniversary from all of us at {MessageTemplate.ShopName}. " +
                   "We can prepare a special arrangement for the day - order 3 days ahead for guaranteed delivery.";
        }

        if (IsType(occasionType, "Birthday"))
        {
            return $"Hi {MessageTemplate.FirstName}! Happy early birthday from all of us at {MessageTemplate.ShopName}. " +
                   "Order a fresh bouquet 3 days ahead and we will deliver it on the day.";
        }

        return $"Hi {MessageTemplate.FirstName}! Your special occasion is coming up on {next:MMM d}. " +
               $"Order a fresh arrangement from {MessageTemplate.ShopName} 3 days ahead and we will deliver it on the day.";
    }

    private static string FirstName(string customerName) =>
        customerName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? customerName;

    private static bool IsType(string? occasionType, string type) =>
        string.Equals(occasionType, type, StringComparison.OrdinalIgnoreCase);
}
