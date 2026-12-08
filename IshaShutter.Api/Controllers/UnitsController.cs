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
[Route("api/[controller]")]
[Authorize]
public class UnitsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public UnitsController(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet]
    public async Task<ActionResult<List<UnitDto>>> GetAll()
    {
        var list = await _db.Units
            .AsNoTracking()
            .OrderBy(u => u.UnitName)
            .Select(u => new UnitDto(u.UnitId, u.UnitName))
            .ToListAsync();
        return Ok(list);
    }

    [HttpPost]
    [RequirePrivilege("ITEMS", PrivilegeAction.Add)]
    public async Task<ActionResult<UnitDto>> Create([FromBody] SaveUnitRequest request)
    {
        var name = request.UnitName.Trim();
        if (await _db.Units.AnyAsync(u => u.UnitName == name))
            return BadRequest(new { message = $"Unit '{name}' already exists." });

        var unit = new Unit { UnitName = name };
        _db.Units.Add(unit);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "Units", unit.UnitId.ToString(), $"Created unit '{unit.UnitName}'.");

        return Ok(new UnitDto(unit.UnitId, unit.UnitName));
    }

    [HttpPut("{id:int}")]
    [RequirePrivilege("ITEMS", PrivilegeAction.Edit)]
    public async Task<ActionResult<UnitDto>> Update(int id, [FromBody] SaveUnitRequest request)
    {
        var unit = await _db.Units.FindAsync(id);
        if (unit == null) return NotFound();

        var name = request.UnitName.Trim();
        if (await _db.Units.AnyAsync(u => u.UnitName == name && u.UnitId != id))
            return BadRequest(new { message = $"Unit '{name}' already exists." });

        unit.UnitName = name;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Units", unit.UnitId.ToString(), $"Updated unit '{unit.UnitName}'.");

        return Ok(new UnitDto(unit.UnitId, unit.UnitName));
    }

    [HttpDelete("{id:int}")]
    [RequirePrivilege("ITEMS", PrivilegeAction.Delete)]
    public async Task<IActionResult> Delete(int id)
    {
        var unit = await _db.Units.FindAsync(id);
        if (unit == null) return NotFound();

        if (await _db.Items.AnyAsync(i => i.UnitId == id))
            return BadRequest(new { message = "Cannot delete unit in use by items." });

        unit.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "Units", unit.UnitId.ToString(), $"Deleted unit '{unit.UnitName}'.");

        return NoContent();
    }
}
