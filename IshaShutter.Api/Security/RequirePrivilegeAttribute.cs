using IshaShutter.Api.Data;
using IshaShutter.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace IshaShutter.Api.Security;

public enum PrivilegeAction
{
    View,
    Add,
    Edit,
    Delete,
    Print
}

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public class RequirePrivilegeAttribute : TypeFilterAttribute
{
    public RequirePrivilegeAttribute(string menuCode, PrivilegeAction action)
        : base(typeof(PrivilegeFilter))
    {
        Arguments = new object[] { menuCode, action };
    }
}

public class PrivilegeFilter : IAsyncAuthorizationFilter
{
    private readonly string _menuCode;
    private readonly PrivilegeAction _action;
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;
    private readonly ILicenseService _license;
    private readonly IMemoryCache _cache;

    public PrivilegeFilter(
        string menuCode,
        PrivilegeAction action,
        AppDbContext db,
        ICurrentUserService currentUser,
        ILicenseService license,
        IMemoryCache cache)
    {
        _menuCode = menuCode;
        _action = action;
        _db = db;
        _currentUser = currentUser;
        _license = license;
        _cache = cache;
    }

    private record CachedPriv(bool CanView, bool CanAdd, bool CanEdit, bool CanDelete, bool CanPrint);

    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        if (context.HttpContext.User?.Identity?.IsAuthenticated != true || _currentUser.UserId == null)
        {
            context.Result = new UnauthorizedResult();
            return;
        }

        if (_action != PrivilegeAction.View && await _license.IsExpiredAsync())
        {
            context.Result = new ObjectResult(new
            {
                expired = true,
                licenseStatus = "EXPIRED",
                message = "Application license expired. Only view access is allowed; print, edit, add, and delete are disabled."
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        if (_currentUser.IsAdmin)
        {
            return;
        }

        var userId = _currentUser.UserId.Value;
        var cacheKey = $"UserPrivs_{userId}";
        if (!_cache.TryGetValue(cacheKey, out Dictionary<string, CachedPriv>? privMap) || privMap == null)
        {
            var rows = await (
                from ur in _db.UserRoles.AsNoTracking()
                join rp in _db.RolePrivileges.AsNoTracking() on ur.RoleId equals rp.RoleId
                where ur.UserId == userId && ur.Role.IsActive && rp.Menu.IsActive
                select new
                {
                    rp.Menu.MenuCode,
                    rp.CanView,
                    rp.CanAdd,
                    rp.CanEdit,
                    rp.CanDelete,
                    rp.CanPrint
                }).ToListAsync();

            privMap = rows
                .GroupBy(r => r.MenuCode)
                .ToDictionary(
                    g => g.Key,
                    g => new CachedPriv(
                        g.Any(x => x.CanView),
                        g.Any(x => x.CanAdd),
                        g.Any(x => x.CanEdit),
                        g.Any(x => x.CanDelete),
                        g.Any(x => x.CanPrint)));

            _cache.Set(cacheKey, privMap, TimeSpan.FromMinutes(2));
        }

        if (!privMap.TryGetValue(_menuCode, out var priv))
        {
            context.Result = new ForbidResult();
            return;
        }

        var allowed = _action switch
        {
            PrivilegeAction.View => priv.CanView,
            PrivilegeAction.Add => priv.CanAdd,
            PrivilegeAction.Edit => priv.CanEdit,
            PrivilegeAction.Delete => priv.CanDelete,
            PrivilegeAction.Print => priv.CanPrint,
            _ => false
        };

        if (!allowed)
        {
            context.Result = new ForbidResult();
        }
    }
}
