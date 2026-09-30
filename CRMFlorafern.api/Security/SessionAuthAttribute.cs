using CRMFlorafern.domain.Enums;
using CRMFlorafern.infrastructure.data;
using CRMFlorafern.infrastructure.Tenancy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;

namespace CRMFlorafern.api.Security;

/// <summary>
/// Requires a valid X-Session-Token (from /api/auth/login) and, optionally, one of the given roles.
///
///   [SessionAuth]                                  any signed-in user
///   [SessionAuth(UserRole.Owner, UserRole.Manager)] only Owner or Manager
///
/// Returns 401 when the token is missing/expired/unknown, and 403 when the role is not allowed or the
/// user's shop is deactivated or its subscription has expired. On success it selects the user's shop
/// in ITenantContext, so all queries in the request are limited to that shop.
/// It can be placed on a controller or on a single action (both are checked).
/// Plan-based limits are a separate attribute: see RequireFeatureAttribute.
///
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

        // The account and its shop come from the master database; the shop's database is only chosen
        // below, from that record (never from anything the client sends).
        var master = http.RequestServices.GetRequiredService<MasterDbContext>();
        var shops = http.RequestServices.GetRequiredService<ITenantDbFactory>();

        var user = await ShopAccess.LoadAsync(master, shops, userId);

        if (user is null || !user.UserIsActive)
        {
            context.Result = new UnauthorizedObjectResult(new
            {
                message = "Your account is not active. Please sign in again."
            });
            return;
        }

        // Shop deactivated or subscription expired: the session is valid, but the shop may not be used.
        if (user.DenialReason is string reason)
        {
            context.Result = new ObjectResult(new { message = reason })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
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

        // Terms of use: enforced here, not only by the app. Everyone, the Super Admin included (the app
        // asks them too), must accept the current version first - except on [AllowWithoutTerms] endpoints.
        if (!user.TermsAgreed &&
            !context.ActionDescriptor.EndpointMetadata.OfType<AllowWithoutTermsAttribute>().Any())
        {
            context.Result = new ObjectResult(new { message = TermsOfUse.NotAcceptedMessage })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        http.Items[UserIdKey] = userId;
        http.Items[UserRoleKey] = user.Role;

        // From here on, the request's TenantDbContext is this user's shop's database (and only that one).
        user.ApplyTo(http.RequestServices.GetRequiredService<ITenantContext>());

        await next();
    }
}