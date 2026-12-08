using IshaShutter.Api.Data;
using IshaShutter.Api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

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

    public PrivilegeFilter(
        string menuCode,
        PrivilegeAction action,
        AppDbContext db,
        ICurrentUserService currentUser,
        ILicenseService license)
    {
        _menuCode = menuCode;
        _action = action;
        _db = db;
        _currentUser = currentUser;
        _license = license;
    }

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

        var roleIds = await _db.UserRoles
            .Where(ur => ur.UserId == _currentUser.UserId.Value && ur.Role.IsActive)
            .Select(ur => ur.RoleId)
            .ToListAsync();

        if (roleIds.Count == 0)
        {
            context.Result = new ForbidResult();
            return;
        }

        var privs = await _db.RolePrivileges
            .Where(rp => roleIds.Contains(rp.RoleId) && rp.Menu.MenuCode == _menuCode && rp.Menu.IsActive)
            .ToListAsync();

        var allowed = _action switch
        {
            PrivilegeAction.View => privs.Any(p => p.CanView),
            PrivilegeAction.Add => privs.Any(p => p.CanAdd),
            PrivilegeAction.Edit => privs.Any(p => p.CanEdit),
            PrivilegeAction.Delete => privs.Any(p => p.CanDelete),
            PrivilegeAction.Print => privs.Any(p => p.CanPrint),
            _ => false
        };

        if (!allowed)
        {
            context.Result = new ForbidResult();
        }
    }
}
