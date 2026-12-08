using IshaShutter.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace IshaShutter.Api.Services;

public interface ILicenseService
{
    Task<bool> IsExpiredAsync();
}

public class LicenseService : ILicenseService
{
    private readonly AppDbContext _db;

    public LicenseService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<bool> IsExpiredAsync()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var hasValidLicense = await _db.AppLicenses
            .AsNoTracking()
            .AnyAsync(l => l.IsActive && l.StartDate <= today && l.EndDate >= today);

        return !hasValidLicense;
    }
}
