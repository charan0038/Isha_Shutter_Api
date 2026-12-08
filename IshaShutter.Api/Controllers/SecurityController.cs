using IshaShutter.Api.Data;
using IshaShutter.Api.DTOs;
using IshaShutter.Api.Models;
using IshaShutter.Api.Security;
using IshaShutter.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace IshaShutter.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SecurityController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly IMemoryCache _cache;

    public SecurityController(AppDbContext db, IAuditService audit, IMemoryCache cache)
    {
        _db = db;
        _audit = audit;
        _cache = cache;
    }

    // ==================== ROLES ====================
    [HttpGet("roles")]
    [RequirePrivilege("SECURITY", PrivilegeAction.View)]
    public async Task<ActionResult<List<RoleDto>>> GetRoles()
    {
        var list = await _db.Roles
            .OrderBy(r => r.RoleId)
            .Select(r => new RoleDto(r.RoleId, r.RoleName, r.Description, r.IsActive))
            .ToListAsync();
        return Ok(list);
    }

    [HttpPost("roles")]
    [RequirePrivilege("SECURITY", PrivilegeAction.Add)]
    public async Task<ActionResult<RoleDto>> CreateRole([FromBody] SaveRoleRequest request)
    {
        var name = request.RoleName.Trim();
        if (await _db.Roles.AnyAsync(r => r.RoleName == name))
            return BadRequest(new { message = $"Role '{name}' already exists." });

        var role = new Role { RoleName = name, Description = request.Description?.Trim(), IsActive = request.IsActive };
        _db.Roles.Add(role);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "Roles", role.RoleId.ToString(), $"Created role '{role.RoleName}'.");

        return Ok(new RoleDto(role.RoleId, role.RoleName, role.Description, role.IsActive));
    }

    [HttpPut("roles/{id:int}")]
    [RequirePrivilege("SECURITY", PrivilegeAction.Edit)]
    public async Task<ActionResult<RoleDto>> UpdateRole(int id, [FromBody] SaveRoleRequest request)
    {
        var role = await _db.Roles.FindAsync(id);
        if (role == null) return NotFound();

        var name = request.RoleName.Trim();
        if (await _db.Roles.AnyAsync(r => r.RoleName == name && r.RoleId != id))
            return BadRequest(new { message = $"Role '{name}' already exists." });

        role.RoleName = name;
        role.Description = request.Description?.Trim();
        role.IsActive = request.IsActive;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Roles", role.RoleId.ToString(), $"Updated role '{role.RoleName}'.");

        return Ok(new RoleDto(role.RoleId, role.RoleName, role.Description, role.IsActive));
    }

    [HttpDelete("roles/{id:int}")]
    [RequirePrivilege("SECURITY", PrivilegeAction.Delete)]
    public async Task<IActionResult> DeleteRole(int id)
    {
        var role = await _db.Roles.FindAsync(id);
        if (role == null) return NotFound();
        if (role.RoleName.Equals("Admin", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Admin role cannot be deleted." });

        role.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "Roles", role.RoleId.ToString(), $"Deleted role '{role.RoleName}'.");
        return NoContent();
    }

    // ==================== USERS ====================
    [HttpGet("users")]
    [RequirePrivilege("SECURITY", PrivilegeAction.View)]
    public async Task<ActionResult<List<UserDto>>> GetUsers()
    {
        var users = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .OrderBy(u => u.FullName)
            .ToListAsync();

        return Ok(users.Select(u => new UserDto(
            u.UserId,
            u.FullName,
            u.UserName,
            u.Email,
            u.Mobile,
            u.IsActive,
            u.LastLoginAt,
            u.UserRoles.Select(ur => ur.RoleId).ToList(),
            u.UserRoles.Select(ur => ur.Role.RoleName).ToList())).ToList());
    }

    [HttpPost("users")]
    [RequirePrivilege("SECURITY", PrivilegeAction.Add)]
    public async Task<ActionResult<UserDto>> CreateUser([FromBody] CreateUserRequest request)
    {
        var userName = request.UserName.Trim();
        if (await _db.Users.AnyAsync(u => u.UserName == userName))
            return BadRequest(new { message = $"Username '{userName}' already exists." });

        var user = new User
        {
            FullName = request.FullName.Trim(),
            UserName = userName,
            Email = request.Email?.Trim(),
            Mobile = request.Mobile?.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
            IsActive = request.IsActive
        };

        _db.Users.Add(user);
        await _db.SaveChangesAsync();

        foreach (var roleId in request.RoleIds.Distinct())
        {
            _db.UserRoles.Add(new UserRole { UserId = user.UserId, RoleId = roleId });
        }
        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "Users", user.UserId.ToString(), $"Created user '{user.UserName}'.");

        var saved = await _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).FirstAsync(u => u.UserId == user.UserId);
        return Ok(new UserDto(
            saved.UserId, saved.FullName, saved.UserName, saved.Email, saved.Mobile, saved.IsActive, saved.LastLoginAt,
            saved.UserRoles.Select(ur => ur.RoleId).ToList(),
            saved.UserRoles.Select(ur => ur.Role.RoleName).ToList()));
    }

    [HttpPut("users/{id:int}")]
    [RequirePrivilege("SECURITY", PrivilegeAction.Edit)]
    public async Task<ActionResult<UserDto>> UpdateUser(int id, [FromBody] UpdateUserRequest request)
    {
        var user = await _db.Users
            .Include(u => u.UserRoles)
            .FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null) return NotFound();

        user.FullName = request.FullName.Trim();
        user.Email = request.Email?.Trim();
        user.Mobile = request.Mobile?.Trim();
        user.IsActive = request.IsActive;
        if (!string.IsNullOrWhiteSpace(request.Password))
        {
            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        // Sync UserRoles carefully with filtered unique index (UserId, RoleId) WHERE IsDeleted = 0
        var existingAll = await _db.UserRoles
            .IgnoreQueryFilters()
            .Where(ur => ur.UserId == id)
            .ToListAsync();

        var desired = request.RoleIds.Distinct().ToHashSet();
        foreach (var ur in existingAll)
        {
            if (desired.Contains(ur.RoleId))
            {
                ur.IsDeleted = false;
                desired.Remove(ur.RoleId);
            }
            else
            {
                ur.IsDeleted = true;
            }
        }

        foreach (var newRoleId in desired)
        {
            _db.UserRoles.Add(new UserRole { UserId = id, RoleId = newRoleId });
        }

        await _db.SaveChangesAsync();
        _cache.Remove($"UserPrivs_{id}");
        await _audit.LogAsync("UPDATE", "Users", user.UserId.ToString(), $"Updated user '{user.UserName}'.");

        var saved = await _db.Users.Include(u => u.UserRoles).ThenInclude(ur => ur.Role).FirstAsync(u => u.UserId == id);
        return Ok(new UserDto(
            saved.UserId, saved.FullName, saved.UserName, saved.Email, saved.Mobile, saved.IsActive, saved.LastLoginAt,
            saved.UserRoles.Select(ur => ur.RoleId).ToList(),
            saved.UserRoles.Select(ur => ur.Role.RoleName).ToList()));
    }

    [HttpDelete("users/{id:int}")]
    [RequirePrivilege("SECURITY", PrivilegeAction.Delete)]
    public async Task<IActionResult> DeleteUser(int id)
    {
        var user = await _db.Users.Include(u => u.UserRoles).FirstOrDefaultAsync(u => u.UserId == id);
        if (user == null) return NotFound();
        if (user.UserName.Equals("admin", StringComparison.OrdinalIgnoreCase))
            return BadRequest(new { message = "Default admin user cannot be deleted." });

        user.IsDeleted = true;
        foreach (var ur in user.UserRoles) ur.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "Users", user.UserId.ToString(), $"Deleted user '{user.UserName}'.");
        return NoContent();
    }

    // ==================== MENUS & PRIVILEGES ====================
    [HttpGet("menus")]
    [RequirePrivilege("SECURITY", PrivilegeAction.View)]
    public async Task<ActionResult<List<MenuDto>>> GetMenus()
    {
        var list = await _db.Menus
            .Where(m => m.MenuCode != "AUDIT")
            .OrderBy(m => m.SortOrder)
            .Select(m => new MenuDto(m.MenuId, m.MenuCode, m.MenuName, m.ParentId, m.RoutePath, m.IconName, m.SortOrder, m.IsActive))
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("privileges/{roleId:int}")]
    [RequirePrivilege("SECURITY", PrivilegeAction.View)]
    public async Task<ActionResult<List<RolePrivilegeItemDto>>> GetRolePrivileges(int roleId)
    {
        var menus = await _db.Menus.Where(m => m.IsActive && m.MenuCode != "AUDIT").OrderBy(m => m.SortOrder).ToListAsync();
        var privs = await _db.RolePrivileges.Where(rp => rp.RoleId == roleId).ToListAsync();

        var result = menus.Select(m =>
        {
            var p = privs.FirstOrDefault(x => x.MenuId == m.MenuId);
            return new RolePrivilegeItemDto(
                m.MenuId, m.MenuCode, m.MenuName,
                p?.CanView ?? false, p?.CanAdd ?? false, p?.CanEdit ?? false, p?.CanDelete ?? false, p?.CanPrint ?? false);
        }).ToList();

        return Ok(result);
    }

    [HttpPut("privileges/{roleId:int}")]
    [RequirePrivilege("SECURITY", PrivilegeAction.Edit)]
    public async Task<IActionResult> SaveRolePrivileges(int roleId, [FromBody] SaveRolePrivilegesRequest request)
    {
        var role = await _db.Roles.FindAsync(roleId);
        if (role == null) return NotFound();

        var existing = await _db.RolePrivileges
            .IgnoreQueryFilters()
            .Where(rp => rp.RoleId == roleId)
            .ToListAsync();

        foreach (var item in request.Privileges)
        {
            var match = existing.FirstOrDefault(rp => rp.MenuId == item.MenuId);
            if (match == null)
            {
                _db.RolePrivileges.Add(new RolePrivilege
                {
                    RoleId = roleId,
                    MenuId = item.MenuId,
                    CanView = item.CanView,
                    CanAdd = item.CanAdd,
                    CanEdit = item.CanEdit,
                    CanDelete = item.CanDelete,
                    CanPrint = item.CanPrint
                });
            }
            else
            {
                match.IsDeleted = false;
                match.CanView = item.CanView;
                match.CanAdd = item.CanAdd;
                match.CanEdit = item.CanEdit;
                match.CanDelete = item.CanDelete;
                match.CanPrint = item.CanPrint;
            }
        }

        await _db.SaveChangesAsync();
        var affectedUserIds = await _db.UserRoles.AsNoTracking()
            .Where(ur => ur.RoleId == roleId)
            .Select(ur => ur.UserId)
            .Distinct()
            .ToListAsync();
        foreach (var uid in affectedUserIds) _cache.Remove($"UserPrivs_{uid}");
        await _audit.LogAsync("UPDATE", "RolePrivileges", roleId.ToString(), $"Updated privileges for role '{role.RoleName}'.");
        return Ok(new { message = "Privileges saved." });
    }

    // ==================== AUDIT LOGS ====================
    [HttpGet("audit-logs")]
    [RequirePrivilege("AUDIT", PrivilegeAction.View)]
    public async Task<ActionResult<List<AuditLogDto>>> GetAuditLogs([FromQuery] string? action, [FromQuery] string? search, [FromQuery] int take = 100)
    {
        var users = await _db.Users.IgnoreQueryFilters().ToDictionaryAsync(u => u.UserId, u => u.UserName);
        var query = _db.AuditLogs.AsQueryable();

        if (!string.IsNullOrWhiteSpace(action) && action != "ALL")
            query = query.Where(a => a.Action == action);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(a => (a.TableName != null && a.TableName.Contains(s)) || (a.Details != null && a.Details.Contains(s)));
        }

        var logs = await query
            .OrderByDescending(a => a.CreatedAt)
            .Take(Math.Clamp(take, 10, 500))
            .ToListAsync();

        return Ok(logs.Select(a => new AuditLogDto(
            a.AuditId,
            a.UserId,
            a.UserId.HasValue && users.TryGetValue(a.UserId.Value, out var uname) ? uname : "System",
            a.Action,
            a.TableName,
            a.RecordId,
            a.Details,
            a.CreatedAt)).ToList());
    }
}
