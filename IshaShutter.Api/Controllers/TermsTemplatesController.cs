using IshaShutter.Api.Data;
using IshaShutter.Api.DTOs;
using IshaShutter.Api.Models;
using IshaShutter.Api.Security;
using IshaShutter.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IshaShutter.Api.Controllers;

[ApiController]
[Route("api/terms-templates")]
[Authorize]
public class TermsTemplatesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public TermsTemplatesController(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet("default/{docType}")]
    public async Task<ActionResult<TermsTemplateDto?>> GetDefault(string docType)
    {
        var type = docType.Trim().ToUpperInvariant();
        var t = await _db.TermsTemplates
            .AsNoTracking()
            .Where(x => x.DocType == type && x.IsActive)
            .OrderByDescending(x => x.IsDefault)
            .FirstOrDefaultAsync();

        if (t == null) return Ok(null);
        return Ok(new TermsTemplateDto(t.TermsId, t.Title, t.DocType, t.TermsText, t.IsDefault, t.IsActive));
    }

    [HttpGet]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.View)]
    public async Task<ActionResult<List<TermsTemplateDto>>> GetAll()
    {
        var list = await _db.TermsTemplates
            .AsNoTracking()
            .OrderBy(t => t.DocType)
            .ThenByDescending(t => t.IsDefault)
            .Select(t => new TermsTemplateDto(t.TermsId, t.Title, t.DocType, t.TermsText, t.IsDefault, t.IsActive))
            .ToListAsync();
        return Ok(list);
    }

    [HttpPost]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.Add)]
    public async Task<ActionResult<TermsTemplateDto>> Create([FromBody] SaveTermsTemplateRequest request)
    {
        var docType = request.DocType.Trim().ToUpperInvariant();
        if (request.IsDefault)
        {
            var others = await _db.TermsTemplates.Where(t => t.DocType == docType && t.IsDefault).ToListAsync();
            foreach (var o in others) o.IsDefault = false;
        }

        var item = new TermsTemplate
        {
            Title = request.Title.Trim(),
            DocType = docType,
            TermsText = request.TermsText.Trim(),
            IsDefault = request.IsDefault,
            IsActive = request.IsActive
        };

        _db.TermsTemplates.Add(item);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "TermsTemplates", item.TermsId.ToString(), $"Created terms '{item.Title}'.");

        return Ok(new TermsTemplateDto(item.TermsId, item.Title, item.DocType, item.TermsText, item.IsDefault, item.IsActive));
    }

    [HttpPut("{id:int}")]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.Edit)]
    public async Task<ActionResult<TermsTemplateDto>> Update(int id, [FromBody] SaveTermsTemplateRequest request)
    {
        var item = await _db.TermsTemplates.FindAsync(id);
        if (item == null) return NotFound();

        var docType = request.DocType.Trim().ToUpperInvariant();
        if (request.IsDefault)
        {
            var others = await _db.TermsTemplates.Where(t => t.DocType == docType && t.TermsId != id && t.IsDefault).ToListAsync();
            foreach (var o in others) o.IsDefault = false;
        }

        item.Title = request.Title.Trim();
        item.DocType = docType;
        item.TermsText = request.TermsText.Trim();
        item.IsDefault = request.IsDefault;
        item.IsActive = request.IsActive;

        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "TermsTemplates", item.TermsId.ToString(), $"Updated terms '{item.Title}'.");

        return Ok(new TermsTemplateDto(item.TermsId, item.Title, item.DocType, item.TermsText, item.IsDefault, item.IsActive));
    }

    [HttpDelete("{id:int}")]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.Delete)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.TermsTemplates.FindAsync(id);
        if (item == null) return NotFound();

        item.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "TermsTemplates", item.TermsId.ToString(), $"Deleted terms '{item.Title}'.");

        return NoContent();
    }
}
