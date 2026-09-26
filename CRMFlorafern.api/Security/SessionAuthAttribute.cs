using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace CRMFlorafern.api.Security;

/// <summary>
/// Requires a valid X-Session-Token (from /api/auth/login) and, optionally, one of the given roles.
///
///   [SessionAuth]                                  any signed-in user
///   [SessionAuth(UserRole.Owner, UserRole.Manager)] only Owner or Manager
///
/// Returns 401 when the token is missing/expired/unknown and 403 when the role is not allowed.
/// It can be placed on a controller or on a single action (both are checked).
///
/// Place in: CRMFlorafern.api/Security/SessionAuthAttribute.cs
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class SessionAuthAttribute : Attribute, IAsyncActionFilter
{
    public const string UserIdKey = "Florafern.UserId";
    public const string UserRoleKey = "Florafern.UserRole";

    private readonly UserRole[] _allowedRoles;

    public SessionAuthAttribute(params UserRole[] allowedRoles)
    {
        _allowedRoles = allowedRoles;
    }

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var http = context.HttpContext;

        string? token = http.Request.Headers["X-Session-Token"].FirstOrDefault();

        if (string.IsNullOrWhiteSpace(token) ||
            !SessionStore.TryGet(token, out int userId))
        {
            context.Result = new UnauthorizedObjectResult(new
            {
                message = "Your session has expired. Please sign in again."
            });
            return;
        }

        var db = http.RequestServices.GetRequiredService<CrmDbContext>();

        var user = await db.Users
            .AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new { u.Role, u.IsActive })
            .FirstOrDefaultAsync();

        if (user is null || !user.IsActive)
        {
            context.Result = new UnauthorizedObjectResult(new
            {
                message = "Your account is not active. Please sign in again."
            });
            return;
        }

        if (_allowedRoles.Length > 0 && !_allowedRoles.Contains(user.Role))
        {
            context.Result = new ObjectResult(new
            {
                message = "Your account does not have permission to do that."
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        http.Items[UserIdKey] = userId;
        http.Items[UserRoleKey] = user.Role;

        await next();
    }
}