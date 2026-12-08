using System.Security.Claims;

namespace IshaShutter.Api.Services;

public interface ICurrentUserService
{
    int? UserId { get; }
    string? UserName { get; }
    List<int> RoleIds { get; }
    bool IsAdmin { get; }
}

public class CurrentUserService : ICurrentUserService
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserService(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public int? UserId
    {
        get
        {
            var claim = _httpContextAccessor.HttpContext?.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return int.TryParse(claim, out var id) ? id : null;
        }
    }

    public string? UserName => _httpContextAccessor.HttpContext?.User?.Identity?.Name;

    public List<int> RoleIds => _httpContextAccessor.HttpContext?.User?
        .FindAll("roleId")
        .Select(c => int.TryParse(c.Value, out var id) ? id : 0)
        .Where(id => id > 0)
        .ToList() ?? new List<int>();

    public bool IsAdmin => _httpContextAccessor.HttpContext?.User?
        .Claims.Any(c => c.Type == ClaimTypes.Role && c.Value.Trim().Equals("Admin", StringComparison.OrdinalIgnoreCase)) ?? false;
}
