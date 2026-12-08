using IshaShutter.Api.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace IshaShutter.Api.Services;

public interface ILicenseService
{
    Task<bool> IsExpiredAsync();
}

public class LicenseService : ILicenseService
{
    private const string CacheKey = "AppLicense_IsExpired";
    private readonly AppDbContext _db;
    private readonly IMemoryCache _cache;

    public LicenseService(AppDbContext db, IMemoryCache cache)
    {
        _db = db;
        _cache = cache;
    }

    public async Task<bool> IsExpiredAsync()
    {
        if (_cache.TryGetValue(CacheKey, out bool cachedExpired))
        {
            return cachedExpired;
        }

        var today = DateOnly.FromDateTime(DateTime.Today);
        var hasValidLicense = await _db.AppLicenses
            .AsNoTracking()
            .AnyAsync(l => l.IsActive && l.StartDate <= today && l.EndDate >= today);

        var isExpired = !hasValidLicense;
        _cache.Set(CacheKey, isExpired, TimeSpan.FromMinutes(2));
        return isExpired;
    }
}
