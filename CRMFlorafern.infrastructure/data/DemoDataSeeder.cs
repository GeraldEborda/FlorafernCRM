using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CRMFlorafern.domain.Entities;
using CRMFlorafern.domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.infrastructure.data;

/// <summary>
/// Fills a shop with realistic demo data so the Business Intelligence screen has something to analyse:
/// flower products, customers (with preferences and birthdays/anniversaries) and sales spread over
/// the last 12 months - 48 customers / 250 sales for Enterprise, fewer for Small and Micro.
///
/// Different customers behave differently on purpose (loyal regulars, customers who went quiet,
/// one-time buyers, brand-new customers) and sales peak around Valentine's Day, Mother's Day,
/// Undas and Christmas - this is what makes the analytics and retention actions meaningful.
///
/// Runs once per shop (the caller selects the shop through ITenantContext first). Bigger plans get a
/// bigger shop, and an Enterprise shop's sales are spread over its branches.
/// It only runs when the shop has fewer sales than its minimum, and never deletes anything.
/// Place in: CRMFlorafern.infrastructure/data/DemoDataSeeder.cs
/// </summary>
public static class DemoDataSeeder
{
    private record DemoSize(int Customers, int Transactions, int MinimumTransactions);

    private static DemoSize SizeFor(SubscriptionTier tier) => tier switch
    {
        SubscriptionTier.Enterprise => new DemoSize(48, 250, 200),
        SubscriptionTier.Small => new DemoSize(32, 160, 120),
        _ => new DemoSize(20, 90, 60)
    };

    private enum Profile { Champion, Loyal, Promising, AtRisk, NeedsAttention, Lost, New }

    private static readonly (string Code, string Name, decimal Price)[] ProductSeeds =
    {
        ("BQ-ROSE12", "Premium Rose Bouquet (12 stems)", 1200m),
        ("BQ-SUN06",  "Sunflower Bouquet (6 stems)",       680m),
        ("BQ-MIX",    "Mixed Flower Bouquet",              850m),
        ("CP-HYD",    "Hydrangea Centerpiece",            1800m),
        ("AR-ORC",    "Purple Orchid Arrangement (Premium)", 4500m),
        ("AR-TUL",    "Lavender Tulip Arrangement",        950m),
        ("BQ-WILD",   "Wildflower Bouquet",                750m),
        ("WR-CARN",   "Carnation Wreath",                  750m),
        ("VS-DEC",    "Decorative Vase",                   350m),
        ("CD-ANN",    "Happy Anniversary Card",             80m),
        ("BQ-LILY",   "Lily Bouquet (6 stems)",            980m),
        ("GB-GIFT",   "Gift Box Arrangement",             1500m),
        ("PT-ORCH",   "Potted Orchid",                    1100m),
        ("ST-ROSE",   "Single Stem Rose",                  120m)
    };

    private static readonly string[] FirstNames =
    {
        "Maria", "Angela", "Sofia", "Miguel", "John", "Liza", "Carlo", "Patricia", "Ramon", "Diane",
        "Marco", "Jessa", "Kristine", "Paolo", "Bianca", "Rafael", "Andrea", "Jerome", "Camille", "Nathan",
        "Isabel", "Gabriel", "Trisha", "Vincent", "Hannah", "Lorenzo", "Erika", "Dominic"
    };

    private static readonly string[] LastNames =
    {
        "Santos", "Reyes", "Cruz", "Bautista", "Garcia", "Dela Cruz", "Mendoza", "Villanueva", "Ramos", "Aquino",
        "Castillo", "Flores", "Torres", "Navarro", "Domingo", "Salazar", "Fernandez", "Lim", "Tan", "Ocampo",
        "Pascual", "Gonzales"
    };

    private static readonly string[] Barangays =
    {
        "Matina", "Buhangin", "Talomo", "Toril", "Lanang", "Bajada", "Poblacion", "Ecoland",
        "Catalunan Grande", "Mintal", "Maa", "Bangkal"
    };

    private static readonly string[] Flowers =
        { "Roses", "Peonies", "Tulips", "Orchids", "Sunflowers", "Hydrangeas", "Lilies", "Carnations", "Mixed Flowers", "Gerbera" };

    private static readonly string[] Colors =
        { "Red", "Pink", "White", "Yellow", "Purple", "Blue", "Orange", "Lavender", "Cream" };

    private static readonly string[] Arrangements =
        { "Bouquets", "Vase Arrangements", "Centerpieces", "Gift Boxes", "Wreaths", "Potted Plants", "Simple Bouquets" };

    public static async Task SeedAsync(CrmDbContext db, SubscriptionTier tier, IReadOnlyList<int> branchIds)
    {
        try
        {
            await SeedInternalAsync(db, SizeFor(tier), (int)tier, branchIds);
        }
        catch (Exception ex)
        {
            // Never stop the API because of demo data.
            Console.WriteLine("Demo data was not created: " + ex.Message);
        }
    }

    private static async Task SeedInternalAsync(CrmDbContext db, DemoSize size, int shopNumber, IReadOnlyList<int> branchIds)
    {
        int existingSales = await db.SalesTransactions.CountAsync();
        if (existingSales >= size.MinimumTransactions || branchIds.Count == 0)
            return;

        var rng = new Random(2026 + shopNumber);   // a different but repeatable mix per shop
        DateTime now = DateTime.UtcNow;

        // ------------------------------------------------- products
        var existingCodes = await db.Products.Select(p => p.ProductCode).ToListAsync();

        foreach (var seed in ProductSeeds)
        {
            if (existingCodes.Contains(seed.Code))
                continue;

            db.Products.Add(new Product
            {
                ProductCode = seed.Code,
                ProductName = seed.Name,
                UnitPrice = seed.Price,
                IsActive = true,
                CreatedAt = now.AddDays(-400)
            });
        }

        await db.SaveChangesAsync();

        var products = await db.Products.Where(p => p.IsActive).ToListAsync();
        if (products.Count == 0)
            return;

        // ------------------------------------------------- customers
        int customerCount = await db.Customers.CountAsync();
        int needed = Math.Max(0, size.Customers - customerCount);

        if (needed > 0)
        {
            var usedNames = new HashSet<string>(
                (await db.Customers.Select(c => c.FirstName + " " + c.LastName).ToListAsync())
                    .Select(n => n.ToLowerInvariant()));

            var usedPhones = new HashSet<string>(
                await db.Customers.Select(c => c.ContactNumber).ToListAsync());

            int created = 0;

            for (int i = 0; created < needed && i < 500; i++)
            {
                int n = i + shopNumber * 7;   // shops get different customer names
                string first = FirstNames[n % FirstNames.Length];
                string last = LastNames[(n * 5 + 3) % LastNames.Length];

                if (!usedNames.Add((first + " " + last).ToLowerInvariant()))
                    continue;

                string phone;
                do { phone = "09" + rng.Next(100000000, 999999999); }
                while (!usedPhones.Add(phone));

                var customer = new Customer
                {
                    FirstName = first,
                    LastName = last,
                    ContactNumber = phone,
                    Email = $"{first}.{last}".ToLowerInvariant().Replace(" ", "") + "@email.com",
                    Address = $"{rng.Next(1, 250)} {Pick(rng, new[] { "Rizal St.", "Quezon Blvd.", "Roxas Ave.", "Bonifacio St.", "Mabini St." })}, " +
                              $"{Pick(rng, Barangays)}, Davao City",
                    IsActive = true,
                    CreatedAt = now.AddDays(-rng.Next(30, 365)),
                    Preference = new CustomerPreference
                    {
                        PreferredFlowerTypes = string.Join(", ", PickMany(rng, Flowers, rng.Next(1, 4))),
                        PreferredColors = string.Join(", ", PickMany(rng, Colors, rng.Next(1, 3))),
                        ArrangementPreferences = string.Join(", ", PickMany(rng, Arrangements, rng.Next(1, 3))),
                        Notes = rng.Next(5) == 0 ? "Prefers morning delivery." : string.Empty,
                        MarketingConsent = rng.Next(10) < 8,
                        PrivacyConsent = true,
                        ConsentDate = now.AddDays(-rng.Next(30, 365))
                    }
                };

                // Birthday for most customers, anniversary for some.
                // A few birthdays fall inside the next two weeks so "occasion" actions have data.
                if (rng.Next(100) < 70)
                {
                    DateTime birthday = created % 8 == 1
                        ? now.AddDays(rng.Next(2, 13))
                        : new DateTime(1990, 1, 1).AddDays(rng.Next(0, 365));

                    customer.Occasions.Add(new CustomerOccasion
                    {
                        OccasionType = "Birthday",
                        PersonAssociated = $"{first} {last}",
                        OccasionDate = new DateTime(rng.Next(1968, 2003), birthday.Month, Math.Min(birthday.Day, 28)),
                        ReminderEnabled = true
                    });
                }

                if (rng.Next(100) < 25)
                {
                    customer.Occasions.Add(new CustomerOccasion
                    {
                        OccasionType = "Anniversary",
                        PersonAssociated = $"{first} & {Pick(rng, FirstNames)}",
                        OccasionDate = new DateTime(rng.Next(2004, 2023), rng.Next(1, 13), rng.Next(1, 28)),
                        ReminderEnabled = true
                    });
                }

                db.Customers.Add(customer);
                created++;
            }

            await db.SaveChangesAsync();
        }

        // ------------------------------------------------- transactions
        var customersWithSales = (await db.SalesTransactions
                .Select(s => s.CustomerId)
                .Distinct()
                .ToListAsync())
            .ToHashSet();

        var targets = await db.Customers
            .Where(c => c.IsActive && !customersWithSales.Contains(c.CustomerId))
            .OrderBy(c => c.CustomerId)
            .ToListAsync();

        if (targets.Count == 0)
            return;

        // Same mix of customer types every time (deterministic shuffle)
        var pattern = new List<Profile>();
        pattern.AddRange(Enumerable.Repeat(Profile.Champion, 5));
        pattern.AddRange(Enumerable.Repeat(Profile.Loyal, 10));
        pattern.AddRange(Enumerable.Repeat(Profile.Promising, 8));
        pattern.AddRange(Enumerable.Repeat(Profile.AtRisk, 9));
        pattern.AddRange(Enumerable.Repeat(Profile.NeedsAttention, 5));
        pattern.AddRange(Enumerable.Repeat(Profile.Lost, 7));
        pattern.AddRange(Enumerable.Repeat(Profile.New, 4));
        pattern = pattern.OrderBy(_ => rng.Next()).ToList();

        var plan = new Dictionary<Customer, (Profile Profile, List<DateTime> Dates)>();

        for (int i = 0; i < targets.Count; i++)
        {
            var profile = pattern[i % pattern.Count];
            plan[targets[i]] = (profile, MakeDates(profile, rng, now));
        }

        // Seasonal peaks: Valentine's, Mother's Day, Undas, Christmas
        var events = new (int Month, int Day)[] { (2, 14), (5, 10), (11, 1), (12, 22) };
        var eventDates = new List<DateTime>();

        foreach (var (month, day) in events)
        {
            var date = new DateTime(now.Year, month, day, 0, 0, 0, DateTimeKind.Utc);
            if (date > now.AddDays(-2))
                date = date.AddYears(-1);
            if (date < now.AddDays(-360))
                continue;

            eventDates.Add(date);

            var active = plan
                .Where(p => p.Value.Dates.Min() <= date && p.Value.Dates.Max() >= date &&
                            p.Value.Profile != Profile.Lost)
                .Select(p => p.Key)
                .OrderBy(_ => rng.Next())
                .Take(rng.Next(9, 15))
                .ToList();

            foreach (var c in active)
                plan[c].Dates.Add(date.AddDays(rng.Next(-2, 2)));
        }

        // Make sure we reach the target number of sales.
        int planned = plan.Values.Sum(v => v.Dates.Count);
        int wanted = Math.Max(0, size.Transactions - existingSales);
        var regulars = plan.Where(p => p.Value.Profile is Profile.Champion or Profile.Loyal).Select(p => p.Key).ToList();

        while (planned < wanted && regulars.Count > 0)
        {
            var c = regulars[rng.Next(regulars.Count)];
            var span = plan[c].Dates;
            var min = span.Min();
            var max = span.Max();
            var extra = min.AddDays(rng.NextDouble() * (max - min).TotalDays);
            span.Add(extra);
            planned++;
        }

        // Build the sales. Each customer has a home branch where most of their sales happen.
        var newSales = new List<SalesTransaction>();

        foreach (var (customer, entry) in plan)
        {
            var dates = entry.Dates.OrderBy(d => d).ToList();
            int homeBranchId = branchIds[customer.CustomerId % branchIds.Count];

            foreach (var rawDate in dates)
            {
                DateTime date = rawDate.Date.AddHours(rng.Next(1, 10)).AddMinutes(rng.Next(0, 60));
                if (date > now)
                    date = now.AddMinutes(-rng.Next(5, 600));

                bool isEvent = eventDates.Any(e => Math.Abs((rawDate.Date - e.Date).TotalDays) <= 2);

                var details = MakeBasket(rng, products, entry.Profile, isEvent);
                decimal total = details.Sum(d => d.Subtotal);

                int daysAgo = (int)(now - date).TotalDays;
                decimal paid = total;
                string status = "Fully Paid";

                if (daysAgo <= 60)
                {
                    int roll = rng.Next(100);

                    if (roll < 12)
                    {
                        paid = Math.Round(total * 0.5m / 10m) * 10m;
                        status = "Partial";
                    }
                    else if (roll < 18)
                    {
                        paid = 0m;
                        status = "Credit";
                    }
                }

                decimal remaining = total - paid;

                newSales.Add(new SalesTransaction
                {
                    CustomerId = customer.CustomerId,
                    BranchId = rng.Next(100) < 85 ? homeBranchId : branchIds[rng.Next(branchIds.Count)],
                    TransactionDate = date,
                    Subtotal = total,
                    Discount = 0m,
                    TotalAmount = total,
                    AmountPaid = paid,
                    RemainingBalance = remaining,
                    PaymentStatus = status,
                    PaymentMethod = PickPayment(rng),
                    SalesDetails = details
                });

                customer.OutstandingBalance += remaining;
                customer.LoyaltyPoints += (int)Math.Floor(total / 100m);
            }

            customer.CreatedAt = dates.First().AddDays(-rng.Next(0, 6));
        }

        db.SalesTransactions.AddRange(newSales);
        await db.SaveChangesAsync();

        Console.WriteLine($"Demo data created: {newSales.Count} sales for {plan.Count} customers.");
    }

    // ---------------------------------------------------------
    // Purchase dates per customer type
    // ---------------------------------------------------------

    private static List<DateTime> MakeDates(Profile profile, Random rng, DateTime now)
    {
        switch (profile)
        {
            case Profile.Champion:
                return Series(rng, now, rng.Next(320, 360), 20, 35, 2, 30);

            case Profile.Loyal:
                return Series(rng, now, rng.Next(280, 340), 35, 55, 15, 75);

            case Profile.AtRisk:
                return Series(rng, now, rng.Next(300, 350), 30, 50, 100, 170);

            case Profile.Lost:
                return Series(rng, now, rng.Next(340, 364), 40, 60, 190, 300);

            case Profile.NeedsAttention:
                return new List<DateTime> { now.AddDays(-rng.Next(100, 170)) };

            case Profile.New:
                return new List<DateTime> { now.AddDays(-rng.Next(3, 25)) };

            default: // Promising
                {
                    int last = rng.Next(14, 60);
                    var list = new List<DateTime> { now.AddDays(-last) };

                    if (rng.Next(2) == 0)
                        list.Add(now.AddDays(-(last + rng.Next(12, 30))));

                    return list;
                }
        }
    }

    private static List<DateTime> Series(
        Random rng, DateTime now, int startAgo, int gapMin, int gapMax, int lastMin, int lastMax)
    {
        int lastAgo = rng.Next(lastMin, lastMax + 1);
        startAgo = Math.Min(364, Math.Max(startAgo, lastAgo + gapMax * 2));

        var dates = new List<DateTime>();
        int ago = startAgo;

        while (ago > lastAgo)
        {
            dates.Add(now.AddDays(-ago));
            ago -= rng.Next(gapMin, gapMax + 1);
        }

        dates.Add(now.AddDays(-lastAgo));
        return dates;
    }

    // ---------------------------------------------------------
    // Baskets, payment methods, helpers
    // ---------------------------------------------------------

    private static List<SalesDetail> MakeBasket(Random rng, List<Product> products, Profile profile, bool isEvent)
    {
        var details = new List<SalesDetail>();
        var chosen = new HashSet<int>();

        int lines = profile == Profile.Champion ? rng.Next(1, 4) : rng.Next(1, 3);

        for (int i = 0; i < lines; i++)
        {
            Product product;

            if (i == 0 && isEvent)
                product = products.FirstOrDefault(p => p.ProductCode == "BQ-ROSE12") ?? WeightedPick(rng, products, profile);
            else
                product = WeightedPick(rng, products, profile);

            if (!chosen.Add(product.ProductId))
                continue;

            int roll = rng.Next(100);
            int quantity = roll < 80 ? 1 : roll < 95 ? 2 : 3;

            if (product.UnitPrice >= 3000m)
                quantity = 1;

            details.Add(new SalesDetail
            {
                ProductId = product.ProductId,
                Quantity = quantity,
                UnitPrice = product.UnitPrice,
                Discount = 0m,
                Subtotal = product.UnitPrice * quantity
            });
        }

        return details;
    }

    private static Product WeightedPick(Random rng, List<Product> products, Profile profile)
    {
        int Weight(Product p)
        {
            int w = p.UnitPrice > 2500m ? 1 : p.UnitPrice > 1300m ? 3 : 6;

            if (p.ProductCode is "BQ-ROSE12" or "BQ-SUN06" or "BQ-MIX")
                w *= 2;

            if (profile == Profile.Champion && p.UnitPrice > 1300m)
                w += 3;

            return w;
        }

        int total = products.Sum(Weight);
        int pick = rng.Next(total);

        foreach (var p in products)
        {
            pick -= Weight(p);
            if (pick < 0)
                return p;
        }

        return products[0];
    }

    private static string PickPayment(Random rng)
    {
        int roll = rng.Next(100);
        return roll < 38 ? "Cash" : roll < 70 ? "GCash" : roll < 82 ? "PayMaya" : "Card";
    }

    private static T Pick<T>(Random rng, T[] items) => items[rng.Next(items.Length)];

    private static List<T> PickMany<T>(Random rng, T[] items, int count) =>
        items.OrderBy(_ => rng.Next()).Take(count).ToList();
}
