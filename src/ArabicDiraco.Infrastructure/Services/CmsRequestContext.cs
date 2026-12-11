using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Hosting;
using ArabicDiraco.Application.Cms;
using ArabicDiraco.Domain.Enums;

namespace ArabicDiraco.Infrastructure.Services;

/// <summary>
/// The signed-in user and environment of the current HTTP request, read from the validated JWT. When the service scope
/// carries an actor (<see cref="CmsActorHolder"/>), that actor is reported instead: an approved operation running as its
/// requester, an AI agent, an automation or the system. The request's IP address and user agent are kept either way.
/// </summary>
public sealed class CmsRequestContext : ICmsRequestContext
{
    private readonly IHttpContextAccessor _http;
    private readonly IHostEnvironment _environment;
    private readonly CmsActorHolder _holder;

    public CmsRequestContext(IHttpContextAccessor http, IHostEnvironment environment, CmsActorHolder holder)
    {
        _http = http;
        _environment = environment;
        _holder = holder;
    }

    private CmsActor? Actor => _holder.Actor;

    private ClaimsPrincipal? User => _http.HttpContext?.User;

    private bool WebAuthenticated => User?.Identity?.IsAuthenticated ?? false;

    public bool IsAuthenticated => Actor is { } a ? a.UserId is not null : WebAuthenticated;

    public Guid? UserId
    {
        get
        {
            if (Actor is { } a) return a.UserId;
            if (!WebAuthenticated) return null;
            var sub = User?.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User?.FindFirst("sub")?.Value;
            return Guid.TryParse(sub, out var id) ? id : null;
        }
    }

    public string? Email => Actor is { } a
        ? a.Email
        : WebAuthenticated ? User?.FindFirst(ClaimTypes.Email)?.Value ?? User?.FindFirst("email")?.Value : null;

    public UserRole? Role => Actor is { } a
        ? a.Role
        : WebAuthenticated && Enum.TryParse<UserRole>(User?.FindFirst(ClaimTypes.Role)?.Value, out var role) ? role : null;

    public string? IpAddress => _http.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public string? UserAgent
    {
        get
        {
            var agent = _http.HttpContext?.Request.Headers.UserAgent.ToString();
            return string.IsNullOrEmpty(agent) ? null : agent.Length > 500 ? agent[..500] : agent;
        }
    }

    public string Environment => _environment.EnvironmentName;

    public string ActorType => Actor?.ActorType ?? (WebAuthenticated ? CmsActorTypes.User : CmsActorTypes.System);

    public string? ActorId => Actor?.ActorId;

    public Guid? OnBehalfOfUserId => Actor?.OnBehalfOfUserId;

    public CmsApprovalGrant? Approval => Actor?.Approval;
}
