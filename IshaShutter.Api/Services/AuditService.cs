using IshaShutter.Api.Data;
using IshaShutter.Api.Models;

namespace IshaShutter.Api.Services;

public interface IAuditService
{
    Task LogAsync(string action, string? tableName, string? recordId, string? details, int? userIdOverride = null);
}

public class AuditService : IAuditService
{
    private readonly AppDbContext _db;
    private readonly ICurrentUserService _currentUser;

    public AuditService(AppDbContext db, ICurrentUserService currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task LogAsync(string action, string? tableName, string? recordId, string? details, int? userIdOverride = null)
    {
        _db.AuditLogs.Add(new AuditLog
        {
            UserId = userIdOverride ?? _currentUser.UserId,
            Action = action,
            TableName = tableName,
            RecordId = recordId,
            Details = details,
            CreatedAt = DateTime.UtcNow
        });
        await _db.SaveChangesAsync();
    }
}
