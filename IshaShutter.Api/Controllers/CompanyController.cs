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
public class CompanyController : ControllerBase
{
    private const string CompanyCacheKey = "CompanyProfile_Default";
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly IWebHostEnvironment _env;
    private readonly IMemoryCache _cache;

    public CompanyController(AppDbContext db, IAuditService audit, IWebHostEnvironment env, IMemoryCache cache)
    {
        _db = db;
        _audit = audit;
        _env = env;
        _cache = cache;
    }

    [HttpGet]
    public async Task<ActionResult<CompanyProfileDto>> GetProfile()
    {
        if (_cache.TryGetValue(CompanyCacheKey, out CompanyProfileDto? cached) && cached != null)
        {
            return Ok(cached);
        }

        var company = await _db.CompanyProfiles
            .AsNoTracking()
            .Include(c => c.BankAccounts)
            .FirstOrDefaultAsync();

        if (company == null) return NotFound();
        var dto = company.ToDto();
        _cache.Set(CompanyCacheKey, dto, TimeSpan.FromMinutes(5));
        return Ok(dto);
    }

    [HttpPut]
    [RequirePrivilege("COMPANY", PrivilegeAction.Edit)]
    public async Task<ActionResult<CompanyProfileDto>> UpdateProfile([FromBody] SaveCompanyProfileRequest request)
    {
        var company = await _db.CompanyProfiles
            .Include(c => c.BankAccounts)
            .FirstOrDefaultAsync();

        if (company == null)
        {
            company = new CompanyProfile();
            _db.CompanyProfiles.Add(company);
        }

        company.CompanyName = request.CompanyName.Trim();
        company.Tagline = request.Tagline?.Trim();
        company.Gstin = request.Gstin?.Trim().ToUpperInvariant();
        company.AddressLine1 = request.AddressLine1?.Trim();
        company.AddressLine2 = request.AddressLine2?.Trim();
        company.City = request.City?.Trim();
        company.State = request.State?.Trim();
        company.StateCode = request.StateCode?.Trim();
        company.Pincode = request.Pincode?.Trim();
        company.Phone = request.Phone?.Trim();
        company.Email = request.Email?.Trim();
        company.Website = request.Website?.Trim();
        if (request.LogoPath != null) company.LogoPath = request.LogoPath;
        if (request.SignaturePath != null) company.SignaturePath = request.SignaturePath;

        await _db.SaveChangesAsync();
        _cache.Remove(CompanyCacheKey);
        await _audit.LogAsync("UPDATE", "CompanyProfile", company.CompanyId.ToString(), $"Updated company profile '{company.CompanyName}'.");

        return Ok(company.ToDto());
    }

    [HttpPost("upload/{kind}")]
    [RequirePrivilege("COMPANY", PrivilegeAction.Edit)]
    public async Task<IActionResult> UploadAsset(string kind, IFormFile file)
    {
        if (kind is not ("logo" or "signature"))
            return BadRequest(new { message = "Kind must be 'logo' or 'signature'." });

        if (file == null || file.Length == 0)
            return BadRequest(new { message = "No file uploaded." });

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".png" or ".jpg" or ".jpeg" or ".webp" or ".svg"))
            return BadRequest(new { message = "Only PNG, JPG, WEBP, or SVG images are allowed." });

        var uploadsDir = Path.Combine(_env.ContentRootPath, "wwwroot", "uploads");
        Directory.CreateDirectory(uploadsDir);

        var fileName = $"{kind}-{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}{ext}";
        var fullPath = Path.Combine(uploadsDir, fileName);
        await using (var stream = System.IO.File.Create(fullPath))
        {
            await file.CopyToAsync(stream);
        }

        var relativePath = $"/uploads/{fileName}";
        var company = await _db.CompanyProfiles.FirstOrDefaultAsync();
        if (company != null)
        {
            if (kind == "logo") company.LogoPath = relativePath;
            else company.SignaturePath = relativePath;
            await _db.SaveChangesAsync();
            _cache.Remove(CompanyCacheKey);
            await _audit.LogAsync("UPDATE", "CompanyProfile", company.CompanyId.ToString(), $"Uploaded {kind}: {relativePath}");
        }

        return Ok(new { path = relativePath });
    }

    [HttpPost("banks")]
    [RequirePrivilege("COMPANY", PrivilegeAction.Add)]
    public async Task<ActionResult<BankAccountDto>> AddBank([FromBody] SaveBankAccountRequest request)
    {
        var company = await _db.CompanyProfiles.FirstOrDefaultAsync();
        if (company == null) return BadRequest(new { message = "Company profile not configured." });

        if (request.IsDefault)
        {
            var existing = await _db.BankAccounts.Where(b => b.CompanyId == company.CompanyId && b.IsDefault).ToListAsync();
            foreach (var b in existing) b.IsDefault = false;
        }

        var bank = new BankAccount
        {
            CompanyId = company.CompanyId,
            BankName = request.BankName.Trim(),
            AccountName = request.AccountName.Trim(),
            AccountNumber = request.AccountNumber.Trim(),
            IfscCode = request.IfscCode.Trim().ToUpperInvariant(),
            Branch = request.Branch?.Trim(),
            IsDefault = request.IsDefault,
            IsActive = request.IsActive
        };

        _db.BankAccounts.Add(bank);
        await _db.SaveChangesAsync();
        _cache.Remove(CompanyCacheKey);
        await _audit.LogAsync("CREATE", "BankAccount", bank.BankAccountId.ToString(), $"Added bank '{bank.BankName}'.");

        return Ok(bank.ToDto());
    }

    [HttpPut("banks/{id:int}")]
    [RequirePrivilege("COMPANY", PrivilegeAction.Edit)]
    public async Task<ActionResult<BankAccountDto>> UpdateBank(int id, [FromBody] SaveBankAccountRequest request)
    {
        var bank = await _db.BankAccounts.FindAsync(id);
        if (bank == null) return NotFound();

        if (request.IsDefault)
        {
            var existing = await _db.BankAccounts.Where(b => b.CompanyId == bank.CompanyId && b.BankAccountId != id && b.IsDefault).ToListAsync();
            foreach (var b in existing) b.IsDefault = false;
        }

        bank.BankName = request.BankName.Trim();
        bank.AccountName = request.AccountName.Trim();
        bank.AccountNumber = request.AccountNumber.Trim();
        bank.IfscCode = request.IfscCode.Trim().ToUpperInvariant();
        bank.Branch = request.Branch?.Trim();
        bank.IsDefault = request.IsDefault;
        bank.IsActive = request.IsActive;

        await _db.SaveChangesAsync();
        _cache.Remove(CompanyCacheKey);
        await _audit.LogAsync("UPDATE", "BankAccount", bank.BankAccountId.ToString(), $"Updated bank '{bank.BankName}'.");

        return Ok(bank.ToDto());
    }

    [HttpDelete("banks/{id:int}")]
    [RequirePrivilege("COMPANY", PrivilegeAction.Delete)]
    public async Task<IActionResult> DeleteBank(int id)
    {
        var bank = await _db.BankAccounts.FindAsync(id);
        if (bank == null) return NotFound();

        bank.IsDeleted = true;
        await _db.SaveChangesAsync();
        _cache.Remove(CompanyCacheKey);
        await _audit.LogAsync("DELETE", "BankAccount", bank.BankAccountId.ToString(), $"Deleted bank '{bank.BankName}'.");

        return NoContent();
    }
}
