using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CRMFlorafern.api.Security;

/// <summary>
/// For endpoints that change a customer's points or balance. Customer has a RowVersion, so saving it after
/// someone else changed it throws DbUpdateConcurrencyException. The whole action then runs once more on
/// fresh data (the customer is loaded again, and every check - e.g. enough points - is made again); if that
/// conflicts too, the caller gets 409.
///
///   public Task&lt;ActionResult&lt;X&gt;&gt; Pay(...) => Concurrency.RetryOnceAsync(_db, () => PayCoreAsync(...));
///
/// The action must do all its database work through db and save once, near the end (audit entries are
/// written after that save, so a failed first try leaves none).
/// </summary>
public static class Concurrency
{
    public const string ConflictMessage = "This customer was just updated. Please try again.";

    public static async Task<ActionResult<T>> RetryOnceAsync<T>(TenantDbContext db, Func<Task<ActionResult<T>>> action)
    {
        try
        {
            return await action();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();   // forget the stale customer; the retry loads it again
        }

        try
        {
            return await action();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new ConflictObjectResult(new { message = ConflictMessage });
        }
    }

    public static async Task<IActionResult> RetryOnceAsync(TenantDbContext db, Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
        }

        try
        {
            return await action();
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return new ConflictObjectResult(new { message = ConflictMessage });
        }
    }
}
