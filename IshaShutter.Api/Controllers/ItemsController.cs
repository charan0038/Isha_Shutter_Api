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
public class ItemsController : ControllerBase
{
    private const string LookupCacheKey = "Items_Lookup";
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly IMemoryCache _cache;

    public ItemsController(AppDbContext db, IAuditService audit, IMemoryCache cache)
    {
        _db = db;
        _audit = audit;
        _cache = cache;
    }

    [HttpGet("lookup")]
    public async Task<ActionResult<List<ItemDto>>> Lookup()
    {
        if (_cache.TryGetValue(LookupCacheKey, out List<ItemDto>? cached) && cached != null)
            return Ok(cached);

        var list = await _db.Items
            .AsNoTracking()
            .Where(i => i.IsActive)
            .OrderBy(i => i.ItemName)
            .Select(i => new ItemDto(
                i.ItemId, i.ItemCode, i.ItemName, i.Description, i.HsnCode,
                i.UnitId, i.Unit.UnitName, i.DefaultRate, i.GstPercent, i.IsAreaBased, i.IsActive))
            .ToListAsync();

        _cache.Set(LookupCacheKey, list, TimeSpan.FromMinutes(10));
        return Ok(list);
    }

    [HttpGet]
    [RequirePrivilege("ITEMS", PrivilegeAction.View)]
    public async Task<ActionResult<List<ItemDto>>> GetAll([FromQuery] string? search)
    {
        var query = _db.Items.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(i =>
                i.ItemName.Contains(s) ||
                i.ItemCode.Contains(s) ||
                (i.HsnCode != null && i.HsnCode.Contains(s)));
        }

        var list = await query
            .OrderBy(i => i.ItemName)
            .Select(i => new ItemDto(
                i.ItemId, i.ItemCode, i.ItemName, i.Description, i.HsnCode,
                i.UnitId, i.Unit.UnitName, i.DefaultRate, i.GstPercent, i.IsAreaBased, i.IsActive))
            .ToListAsync();

        return Ok(list);
    }

    [HttpPost]
    [RequirePrivilege("ITEMS", PrivilegeAction.Add)]
    public async Task<ActionResult<ItemDto>> Create([FromBody] SaveItemRequest request)
    {
        var code = request.ItemCode.Trim().ToUpperInvariant();
        if (await _db.Items.AnyAsync(i => i.ItemCode == code))
            return BadRequest(new { message = $"Item code '{code}' already exists." });

        var unit = await _db.Units.FindAsync(request.UnitId);
        if (unit == null) return BadRequest(new { message = "Selected unit does not exist." });

        var item = new Item
        {
            ItemCode = code,
            ItemName = request.ItemName.Trim(),
            Description = request.Description?.Trim(),
            HsnCode = request.HsnCode?.Trim(),
            UnitId = request.UnitId,
            DefaultRate = request.DefaultRate,
            GstPercent = request.GstPercent,
            IsAreaBased = request.IsAreaBased,
            IsActive = request.IsActive
        };

        _db.Items.Add(item);
        await _db.SaveChangesAsync();
        _cache.Remove(LookupCacheKey);
        await _audit.LogAsync("CREATE", "Items", item.ItemId.ToString(), $"Created item '{item.ItemName}' ({item.ItemCode}).");

        return Ok(new ItemDto(
            item.ItemId, item.ItemCode, item.ItemName, item.Description, item.HsnCode,
            item.UnitId, unit.UnitName, item.DefaultRate, item.GstPercent, item.IsAreaBased, item.IsActive));
    }

    [HttpPut("{id:int}")]
    [RequirePrivilege("ITEMS", PrivilegeAction.Edit)]
    public async Task<ActionResult<ItemDto>> Update(int id, [FromBody] SaveItemRequest request)
    {
        var item = await _db.Items.FindAsync(id);
        if (item == null) return NotFound();

        var code = request.ItemCode.Trim().ToUpperInvariant();
        if (await _db.Items.AnyAsync(i => i.ItemCode == code && i.ItemId != id))
            return BadRequest(new { message = $"Item code '{code}' already exists." });

        var unit = await _db.Units.FindAsync(request.UnitId);
        if (unit == null) return BadRequest(new { message = "Selected unit does not exist." });

        item.ItemCode = code;
        item.ItemName = request.ItemName.Trim();
        item.Description = request.Description?.Trim();
        item.HsnCode = request.HsnCode?.Trim();
        item.UnitId = request.UnitId;
        item.DefaultRate = request.DefaultRate;
        item.GstPercent = request.GstPercent;
        item.IsAreaBased = request.IsAreaBased;
        item.IsActive = request.IsActive;

        await _db.SaveChangesAsync();
        _cache.Remove(LookupCacheKey);
        await _audit.LogAsync("UPDATE", "Items", item.ItemId.ToString(), $"Updated item '{item.ItemName}'.");

        return Ok(new ItemDto(
            item.ItemId, item.ItemCode, item.ItemName, item.Description, item.HsnCode,
            item.UnitId, unit.UnitName, item.DefaultRate, item.GstPercent, item.IsAreaBased, item.IsActive));
    }

    [HttpDelete("{id:int}")]
    [RequirePrivilege("ITEMS", PrivilegeAction.Delete)]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.Items.FindAsync(id);
        if (item == null) return NotFound();

        item.IsDeleted = true;
        await _db.SaveChangesAsync();
        _cache.Remove(LookupCacheKey);
        await _audit.LogAsync("DELETE", "Items", item.ItemId.ToString(), $"Deleted item '{item.ItemName}'.");

        return NoContent();
    }
}
