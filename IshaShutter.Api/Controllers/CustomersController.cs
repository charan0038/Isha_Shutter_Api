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
public class CustomersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;

    public CustomersController(AppDbContext db, IAuditService audit)
    {
        _db = db;
        _audit = audit;
    }

    [HttpGet("lookup")]
    public async Task<ActionResult<List<CustomerDto>>> Lookup()
    {
        var list = await _db.Customers
            .AsNoTracking()
            .Where(c => c.IsActive)
            .OrderBy(c => c.CustomerName)
            .Select(c => new CustomerDto(
                c.CustomerId, c.CustomerCode, c.CustomerName, c.Phone, c.AltPhone,
                c.Email, c.Gstin, c.AddressLine1, c.AddressLine2, c.City,
                c.State, c.StateCode, c.Pincode, c.IsActive))
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet]
    [RequirePrivilege("CUSTOMERS", PrivilegeAction.View)]
    public async Task<ActionResult<List<CustomerDto>>> GetAll([FromQuery] string? search, [FromQuery] bool? activeOnly)
    {
        var query = _db.Customers.AsNoTracking().AsQueryable();
        if (activeOnly == true) query = query.Where(c => c.IsActive);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(c =>
                c.CustomerName.Contains(s) ||
                c.CustomerCode.Contains(s) ||
                c.Phone.Contains(s) ||
                (c.Gstin != null && c.Gstin.Contains(s)) ||
                (c.City != null && c.City.Contains(s)));
        }

        var list = await query
            .OrderBy(c => c.CustomerName)
            .Select(c => new CustomerDto(
                c.CustomerId, c.CustomerCode, c.CustomerName, c.Phone, c.AltPhone,
                c.Email, c.Gstin, c.AddressLine1, c.AddressLine2, c.City,
                c.State, c.StateCode, c.Pincode, c.IsActive))
            .ToListAsync();
        return Ok(list);
    }

    [HttpGet("{id:int}")]
    [RequirePrivilege("CUSTOMERS", PrivilegeAction.View)]
    public async Task<ActionResult<CustomerDto>> GetById(int id)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer == null) return NotFound();
        return Ok(customer.ToDto());
    }

    [HttpPost]
    [RequirePrivilege("CUSTOMERS", PrivilegeAction.Add)]
    public async Task<ActionResult<CustomerDto>> Create([FromBody] SaveCustomerRequest request)
    {
        var code = request.CustomerCode.Trim().ToUpperInvariant();
        if (await _db.Customers.AnyAsync(c => c.CustomerCode == code))
            return BadRequest(new { message = $"Customer code '{code}' already exists." });

        var customer = new Customer
        {
            CustomerCode = code,
            CustomerName = request.CustomerName.Trim(),
            Phone = request.Phone.Trim(),
            AltPhone = request.AltPhone?.Trim(),
            Email = request.Email?.Trim(),
            Gstin = request.Gstin?.Trim().ToUpperInvariant(),
            AddressLine1 = request.AddressLine1?.Trim(),
            AddressLine2 = request.AddressLine2?.Trim(),
            City = request.City?.Trim(),
            State = request.State?.Trim(),
            StateCode = request.StateCode?.Trim(),
            Pincode = request.Pincode?.Trim(),
            IsActive = request.IsActive
        };

        _db.Customers.Add(customer);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "Customers", customer.CustomerId.ToString(), $"Created customer '{customer.CustomerName}' ({customer.CustomerCode}).");

        return CreatedAtAction(nameof(GetById), new { id = customer.CustomerId }, customer.ToDto());
    }

    [HttpPut("{id:int}")]
    [RequirePrivilege("CUSTOMERS", PrivilegeAction.Edit)]
    public async Task<ActionResult<CustomerDto>> Update(int id, [FromBody] SaveCustomerRequest request)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer == null) return NotFound();

        var code = request.CustomerCode.Trim().ToUpperInvariant();
        if (await _db.Customers.AnyAsync(c => c.CustomerCode == code && c.CustomerId != id))
            return BadRequest(new { message = $"Customer code '{code}' already exists." });

        customer.CustomerCode = code;
        customer.CustomerName = request.CustomerName.Trim();
        customer.Phone = request.Phone.Trim();
        customer.AltPhone = request.AltPhone?.Trim();
        customer.Email = request.Email?.Trim();
        customer.Gstin = request.Gstin?.Trim().ToUpperInvariant();
        customer.AddressLine1 = request.AddressLine1?.Trim();
        customer.AddressLine2 = request.AddressLine2?.Trim();
        customer.City = request.City?.Trim();
        customer.State = request.State?.Trim();
        customer.StateCode = request.StateCode?.Trim();
        customer.Pincode = request.Pincode?.Trim();
        customer.IsActive = request.IsActive;

        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Customers", customer.CustomerId.ToString(), $"Updated customer '{customer.CustomerName}'.");

        return Ok(customer.ToDto());
    }

    [HttpDelete("{id:int}")]
    [RequirePrivilege("CUSTOMERS", PrivilegeAction.Delete)]
    public async Task<IActionResult> Delete(int id)
    {
        var customer = await _db.Customers.FindAsync(id);
        if (customer == null) return NotFound();

        var hasDocs = await _db.Quotations.AnyAsync(q => q.CustomerId == id)
                      || await _db.Invoices.AnyAsync(i => i.CustomerId == id);
        if (hasDocs)
            return BadRequest(new { message = "Cannot delete customer linked to existing quotations or invoices. Deactivate instead." });

        customer.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "Customers", customer.CustomerId.ToString(), $"Deleted customer '{customer.CustomerName}'.");

        return NoContent();
    }
}
