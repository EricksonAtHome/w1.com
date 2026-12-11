using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using ArabicDiraco.Application.Cms;

namespace ArabicDiraco.Api.Controllers.v1;

/// <summary>
/// Puts any endpoint behind the central permission engine: <c>[RequirePermission("resource", "action")]</c> runs the
/// same check as the platform services (roles, temporary roles, delegations, approval rules, environments), and refused
/// checks are recorded as security events. Use it on new endpoints instead of role policies.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute : TypeFilterAttribute
{
    public RequirePermissionAttribute(string resource, string action) : base(typeof(RequirePermissionFilter))
    {
        Arguments = new object[] { resource, action };
        Resource = resource;
        Action = action;
    }

    public string Resource { get; }
    public string Action { get; }
}

public sealed class RequirePermissionFilter : IAsyncAuthorizationFilter
{
    private readonly string _resource;
    private readonly string _action;
    private readonly CmsAccessService _access;

    public RequirePermissionFilter(string resource, string action, CmsAccessService access)
    {
        _resource = resource;
        _action = action;
        _access = access;
    }

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        try
        {
            await _access.RequireAsync(_resource, _action, context.HttpContext.RequestAborted);
        }
        catch (CmsException e)
        {
            var requestId = context.HttpContext.Items["RequestId"]?.ToString() ?? context.HttpContext.TraceIdentifier;
            context.Result = new ObjectResult(new
            {
                success = false,
                error = new { code = e.Code, message = e.Message, details = e.Details },
                requestId
            })
            { StatusCode = e.Status };
        }
    }
}

/// <summary>
/// Records requests refused by the original role policies (for example <c>AdminOnly</c>) as security events, so the
/// audit trail shows every refused access, whichever authorization path refused it.
/// </summary>
public sealed class AuditingAuthorizationResultHandler : IAuthorizationMiddlewareResultHandler
{
    private readonly AuthorizationMiddlewareResultHandler _default = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Forbidden && context.User.Identity?.IsAuthenticated == true)
        {
            var sink = context.RequestServices.GetService<ICmsSecurityEventSink>();
            var platform = context.RequestServices.GetService<ICmsRequestContext>();
            if (sink is not null && platform is not null)
            {
                var roles = policy.Requirements.OfType<Microsoft.AspNetCore.Authorization.Infrastructure.RolesAuthorizationRequirement>()
                    .SelectMany(r => r.AllowedRoles).ToList();
                await sink.AccessDeniedAsync(platform, $"endpoint:{context.Request.Path.Value}", context.Request.Method.ToLowerInvariant(),
                    roles.Count > 0 ? $"Requires role: {string.Join(", ", roles)}" : "Refused by policy", context.RequestAborted);
            }
        }
        await _default.HandleAsync(next, context, policy, authorizeResult);
    }
}
