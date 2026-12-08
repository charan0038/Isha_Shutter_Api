using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using IshaShutter.Api.Data;
using IshaShutter.Api.DTOs;
using IshaShutter.Api.Models;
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
    private readonly ILoginThrottleService _throttle;
    private readonly ILicenseService _license;

    public AuthController(
        AppDbContext db,
        IConfiguration config,
        ICurrentUserService currentUser,
        IAuditService audit,
        ILoginThrottleService throttle,
        ILicenseService license)
    {
        _db = db;
        _config = config;
        _currentUser = currentUser;
        _audit = audit;
        _throttle = throttle;
        _license = license;
    }

    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var normalizedUser = request.UserName.Trim().ToLowerInvariant();
        var throttleKey = $"{ip}:{normalizedUser}";

        if (_throttle.IsLockedOut(throttleKey, out var waitSeconds))
        {
            return StatusCode(StatusCodes.Status423Locked, new
            {
                message = $"Incorrect password entered too many times. Please try again in {waitSeconds} seconds.",
                retryAfterSeconds = waitSeconds
            });
        }

        var user = await _db.Users
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.UserName == request.UserName);

        if (user == null || !user.IsActive || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            if (_throttle.RecordFailure(throttleKey, out var lockSeconds))
            {
                return StatusCode(StatusCodes.Status423Locked, new
                {
                    message = $"Incorrect password entered too many times. Please try again in {lockSeconds} seconds.",
                    retryAfterSeconds = lockSeconds
                });
            }

            return Unauthorized(new { message = "Invalid username or password." });
        }

        _throttle.Reset(throttleKey);

        user.LastLoginAt = DateTime.UtcNow;
        var rawRefreshToken = GenerateRefreshToken();
        var refreshDays = _config.GetValue<int>("Jwt:RefreshTokenDays", 30);
        var refreshExpiresAt = DateTime.UtcNow.AddDays(refreshDays);

        _db.UserRefreshTokens.Add(new UserRefreshToken
        {
            UserId = user.UserId,
            TokenHash = HashToken(rawRefreshToken),
            ExpiresAt = refreshExpiresAt,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();

        await _audit.LogAsync("LOGIN", "Users", user.UserId.ToString(), $"User '{user.UserName}' logged in.", user.UserId);

        return Ok(await BuildLoginResponseAsync(user, rawRefreshToken, refreshExpiresAt));
    }

    [HttpPost("refresh")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Refresh([FromBody] RefreshTokenRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.RefreshToken))
            return Unauthorized(new { message = "Refresh token is required." });

        var rawToken = request.RefreshToken.Trim();
        var tokenHash = HashToken(rawToken);
        var stored = await _db.UserRefreshTokens
            .Include(t => t.User)
            .ThenInclude(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(t => t.TokenHash == tokenHash);

        if (stored == null ||
            stored.RevokedAt != null ||
            stored.ExpiresAt <= DateTime.UtcNow ||
            stored.User == null ||
            !stored.User.IsActive ||
            stored.User.IsDeleted)
        {
            return Unauthorized(new { message = "Session expired. Please sign in again." });
        }

        var refreshDays = _config.GetValue<int>("Jwt:RefreshTokenDays", 30);
        stored.ExpiresAt = DateTime.UtcNow.AddDays(refreshDays);
        await _db.SaveChangesAsync();

        return Ok(await BuildLoginResponseAsync(stored.User, rawToken, stored.ExpiresAt));
    }

    [HttpPost("logout")]
    [AllowAnonymous]
    public async Task<IActionResult> Logout([FromBody] LogoutRequest? request)
    {
        if (!string.IsNullOrWhiteSpace(request?.RefreshToken))
        {
            var tokenHash = HashToken(request.RefreshToken.Trim());
            var stored = await _db.UserRefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == tokenHash && t.RevokedAt == null);
            if (stored != null)
            {
                stored.RevokedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync();
            }
        }
        return Ok(new { message = "Logged out." });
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
        await RevokeUserRefreshTokensAsync(user.UserId);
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
        await RevokeUserRefreshTokensAsync(user.UserId);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Users", user.UserId.ToString(), $"Password reset via Forgot Password for '{user.UserName}'.", user.UserId);

        return Ok(new { message = "Password reset successful. You can now sign in." });
    }

    private async Task<List<UserMenuPrivilegeDto>> BuildUserMenusAsync(List<int> roleIds, bool isAdmin)
    {
        var isExpired = await _license.IsExpiredAsync();
        var allMenus = await _db.Menus
            .Where(m => m.IsActive && m.MenuCode != "AUDIT")
            .OrderBy(m => m.SortOrder)
            .ToListAsync();

        if (isAdmin)
        {
            return allMenus.Select(m => new UserMenuPrivilegeDto(
                m.MenuId, m.MenuCode, m.MenuName, m.ParentId, m.RoutePath, m.IconName, m.SortOrder,
                true, !isExpired, !isExpired, !isExpired, !isExpired)).ToList();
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
                !isExpired && mp.Any(p => p.CanAdd),
                !isExpired && mp.Any(p => p.CanEdit),
                !isExpired && mp.Any(p => p.CanDelete),
                !isExpired && mp.Any(p => p.CanPrint)));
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

    private async Task<LoginResponse> BuildLoginResponseAsync(User user, string refreshToken, DateTime refreshExpiresAt)
    {
        var roles = user.UserRoles
            .Where(ur => ur.Role.IsActive)
            .Select(ur => ur.Role)
            .ToList();

        var isAdmin = roles.Any(r => r.RoleName.Equals("Admin", StringComparison.OrdinalIgnoreCase));
        var menus = await BuildUserMenusAsync(roles.Select(r => r.RoleId).ToList(), isAdmin);

        var expiryMinutes = _config.GetValue<int>("Jwt:ExpiryMinutes", 720);
        var expiresAt = DateTime.UtcNow.AddMinutes(expiryMinutes);
        var token = GenerateJwtToken(
            user.UserId,
            user.UserName,
            user.FullName,
            roles.Select(r => r.RoleName).ToList(),
            roles.Select(r => r.RoleId).ToList(),
            expiresAt);

        var dto = new AuthUserDto(
            user.UserId,
            user.FullName,
            user.UserName,
            user.Email,
            user.Mobile,
            roles.Select(r => r.RoleName).ToList(),
            menus);

        return new LoginResponse(token, expiresAt, refreshToken, refreshExpiresAt, dto);
    }

    private async Task RevokeUserRefreshTokensAsync(int userId)
    {
        var activeTokens = await _db.UserRefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ToListAsync();
        foreach (var t in activeTokens)
        {
            t.RevokedAt = DateTime.UtcNow;
        }
    }

    private static string GenerateRefreshToken()
    {
        return Convert.ToBase64String(RandomNumberGenerator.GetBytes(64))
            .Replace('+', '-')
            .Replace('/', '_')
            .TrimEnd('=');
    }

    private static string HashToken(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
