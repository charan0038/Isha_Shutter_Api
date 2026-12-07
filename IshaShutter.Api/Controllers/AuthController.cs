using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using IshaShutter.Api.Data;
using IshaShutter.Api.DTOs;
using IshaShutter.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace IshaShutter.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;
    private readonly ICurrentUserService _currentUser;
    private readonly IAuditService _audit;

    public AuthController(AppDbContext db, IConfiguration config, ICurrentUserService currentUser, IAuditService audit)
    {
        _db = db;
        _config = config;
        _currentUser = currentUser;
        _audit = audit;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var user = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.UserName == request.UserName);

        if (user == null || !user.IsActive || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return Unauthorized(new { message = "Invalid username or password." });
        }

        user.LastLoginAt = DateTime.Now;
        await _db.SaveChangesAsync();

        var roles = user.UserRoles
            .Where(ur => ur.Role.IsActive)
            .Select(ur => ur.Role)
            .ToList();

        var isAdmin = roles.Any(r => r.RoleName.Equals("Admin", StringComparison.OrdinalIgnoreCase));
        var menus = await BuildUserMenusAsync(roles.Select(r => r.RoleId).ToList(), isAdmin);

        var expiryMinutes = _config.GetValue<int>("Jwt:ExpiryMinutes", 720);
        var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);
        var token = GenerateJwtToken(user.UserId, user.UserName, user.FullName, roles.Select(r => r.RoleName).ToList(), roles.Select(r => r.RoleId).ToList(), expiresAt);

        await _audit.LogAsync("LOGIN", "Users", user.UserId.ToString(), $"User '{user.UserName}' logged in.", user.UserId);

        var dto = new AuthUserDto(
            user.UserId,
            user.FullName,
            user.UserName,
            user.Email,
            user.Mobile,
            roles.Select(r => r.RoleName).ToList(),
            menus);

        return Ok(new LoginResponse(token, expiresAt, dto));
    }

    [HttpGet("me")]
    [Authorize]
    public async Task<ActionResult<AuthUserDto>> Me()
    {
        if (_currentUser.UserId == null) return Unauthorized();

        var user = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.UserId == _currentUser.UserId.Value);

        if (user == null || !user.IsActive) return Unauthorized();

        var roles = user.UserRoles.Where(ur => ur.Role.IsActive).Select(ur => ur.Role).ToList();
        var isAdmin = roles.Any(r => r.RoleName.Equals("Admin", StringComparison.OrdinalIgnoreCase));
        var menus = await BuildUserMenusAsync(roles.Select(r => r.RoleId).ToList(), isAdmin);

        return Ok(new AuthUserDto(
            user.UserId,
            user.FullName,
            user.UserName,
            user.Email,
            user.Mobile,
            roles.Select(r => r.RoleName).ToList(),
            menus));
    }

    [HttpPost("change-password")]
    [Authorize]
    public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordRequest request)
    {
        if (_currentUser.UserId == null) return Unauthorized();
        var user = await _db.Users.FindAsync(_currentUser.UserId.Value);
        if (user == null) return NotFound();

        if (!BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
        {
            return BadRequest(new { message = "Current password is incorrect." });
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Users", user.UserId.ToString(), "User changed password.");

        return Ok(new { message = "Password updated successfully." });
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
    {
        var userName = request.UserName.Trim();
        var contact = request.Contact.Trim();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.UserName == userName && u.IsActive);

        if (user == null)
            return BadRequest(new { message = "Username or registered mobile/email did not match." });

        var matchesMobile = !string.IsNullOrWhiteSpace(user.Mobile)
                            && string.Equals(user.Mobile.Trim(), contact, StringComparison.OrdinalIgnoreCase);
        var matchesEmail = !string.IsNullOrWhiteSpace(user.Email)
                           && string.Equals(user.Email.Trim(), contact, StringComparison.OrdinalIgnoreCase);

        if (!matchesMobile && !matchesEmail)
            return BadRequest(new { message = "Username or registered mobile/email did not match." });

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Users", user.UserId.ToString(), $"Password reset via Forgot Password for '{user.UserName}'.", user.UserId);

        return Ok(new { message = "Password reset successful. You can now sign in." });
    }

    private async Task<List<UserMenuPrivilegeDto>> BuildUserMenusAsync(List<int> roleIds, bool isAdmin)
    {
        var allMenus = await _db.Menus
            .Where(m => m.IsActive)
            .OrderBy(m => m.SortOrder)
            .ToListAsync();

        if (isAdmin)
        {
            return allMenus.Select(m => new UserMenuPrivilegeDto(
                m.MenuId, m.MenuCode, m.MenuName, m.ParentId, m.RoutePath, m.IconName, m.SortOrder,
                true, true, true, true, true)).ToList();
        }

        var privs = await _db.RolePrivileges
            .Where(rp => roleIds.Contains(rp.RoleId))
            .ToListAsync();

        var result = new List<UserMenuPrivilegeDto>();
        foreach (var menu in allMenus)
        {
            var mp = privs.Where(p => p.MenuId == menu.MenuId).ToList();
            var canView = mp.Any(p => p.CanView);
            if (!canView) continue;

            result.Add(new UserMenuPrivilegeDto(
                menu.MenuId,
                menu.MenuCode,
                menu.MenuName,
                menu.ParentId,
                menu.RoutePath,
                menu.IconName,
                menu.SortOrder,
                canView,
                mp.Any(p => p.CanAdd),
                mp.Any(p => p.CanEdit),
                mp.Any(p => p.CanDelete),
                mp.Any(p => p.CanPrint)));
        }

        return result;
    }

    private string GenerateJwtToken(int userId, string userName, string fullName, List<string> roleNames, List<int> roleIds, DateTime expiresAt)
    {
        var key = _config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key missing");
        var creds = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)), SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, userId.ToString()),
            new(ClaimTypes.Name, userName),
            new("fullName", fullName)
        };

        foreach (var role in roleNames)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        foreach (var roleId in roleIds)
        {
            claims.Add(new Claim("roleId", roleId.ToString()));
        }

        var token = new JwtSecurityToken(
            issuer: _config["Jwt:Issuer"],
            audience: _config["Jwt:Audience"],
            claims: claims,
            expires: expiresAt,
            signingCredentials: creds);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
