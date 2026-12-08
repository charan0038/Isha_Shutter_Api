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
public class QuotationsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IDocumentNumberService _docNumbers;
    private readonly IAuditService _audit;
    private readonly ICurrentUserService _currentUser;

    public QuotationsController(
        AppDbContext db,
        IDocumentNumberService docNumbers,
        IAuditService audit,
        ICurrentUserService currentUser)
    {
        _db = db;
        _docNumbers = docNumbers;
        _audit = audit;
        _currentUser = currentUser;
    }

    [HttpGet]
    [RequirePrivilege("QUOTATIONS", PrivilegeAction.View)]
    public async Task<ActionResult<List<QuotationListDto>>> GetAll([FromQuery] string? search, [FromQuery] string? status)
    {
        var query = _db.Quotations.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && status != "ALL")
        {
            query = query.Where(q => q.Status == status);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(q =>
                q.QuotNo.Contains(s) ||
                q.Customer.CustomerName.Contains(s) ||
                q.Customer.Phone.Contains(s));
        }

        var list = await query
            .OrderByDescending(q => q.QuotDate)
            .ThenByDescending(q => q.QuotationId)
            .Select(q => new QuotationListDto(
                q.QuotationId,
                q.QuotNo,
                q.QuotDate,
                q.ValidUntil,
                q.CustomerId,
                q.Customer.CustomerName,
                q.Customer.Phone,
                q.SubTotal,
                q.DiscountAmount,
                q.CgstAmount,
                q.SgstAmount,
                q.IgstAmount,
                q.RoundOff,
                q.TotalAmount,
                q.Status,
                q.Items.Count()))
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id:int}")]
    [RequirePrivilege("QUOTATIONS", PrivilegeAction.View)]
    public async Task<ActionResult<QuotationDetailDto>> GetById(int id)
    {
        var quot = await _db.Quotations
            .AsNoTracking()
            .AsSplitQuery()
            .Include(q => q.Customer)
            .Include(q => q.Items)
            .FirstOrDefaultAsync(q => q.QuotationId == id);

        if (quot == null) return NotFound();
        return Ok(quot.ToDetailDto());
    }

    [HttpPost]
    [RequirePrivilege("QUOTATIONS", PrivilegeAction.Add)]
    public async Task<ActionResult<QuotationDetailDto>> Create([FromBody] SaveQuotationRequest request)
    {
        var customer = await _db.Customers.FindAsync(request.CustomerId);
        if (customer == null) return BadRequest(new { message = "Customer not found." });

        var company = await _db.CompanyProfiles.FirstOrDefaultAsync();
        var totals = BillingCalculationService.CalculateTotals(
            request.Items.Select(i => new LineCalculationInput(i.Sq, i.Qty, i.Rate, i.GstPercent)),
            request.DiscountAmount,
            company?.StateCode,
            customer.StateCode);

        await using var tx = await _db.Database.BeginTransactionAsync();

        var quotNo = string.IsNullOrWhiteSpace(request.QuotNo)
            ? await _docNumbers.NextNumberAsync("QUOTATION", request.QuotDate)
            : request.QuotNo.Trim();

        if (await _db.Quotations.AnyAsync(q => q.QuotNo == quotNo))
            return BadRequest(new { message = $"Quotation number '{quotNo}' already exists." });

        var quot = new Quotation
        {
            QuotNo = quotNo,
            QuotDate = request.QuotDate,
            ValidUntil = request.ValidUntil,
            CustomerId = request.CustomerId,
            SubTotal = totals.SubTotal,
            DiscountAmount = totals.DiscountAmount,
            CgstAmount = totals.CgstAmount,
            SgstAmount = totals.SgstAmount,
            IgstAmount = totals.IgstAmount,
            RoundOff = totals.RoundOff,
            TotalAmount = totals.TotalAmount,
            Notes = request.Notes,
            Status = string.IsNullOrWhiteSpace(request.Status) ? "DRAFT" : request.Status.Trim().ToUpperInvariant()
        };

        for (int i = 0; i < request.Items.Count; i++)
        {
            var line = request.Items[i];
            quot.Items.Add(new QuotationItem
            {
                SNo = line.SNo > 0 ? line.SNo : i + 1,
                ItemId = line.ItemId,
                Material = line.Material.Trim(),
                Size = line.Size?.Trim(),
                Sq = line.Sq,
                Qty = line.Qty,
                Rate = line.Rate,
                GstPercent = line.GstPercent,
                Amount = totals.LineAmounts[i]
            });
        }

        _db.Quotations.Add(quot);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _audit.LogAsync("CREATE", "Quotations", quot.QuotationId.ToString(), $"Created quotation {quot.QuotNo} for {customer.CustomerName} (Total: {quot.TotalAmount:N2}).");

        quot.Customer = customer;
        return CreatedAtAction(nameof(GetById), new { id = quot.QuotationId }, quot.ToDetailDto());
    }

    [HttpPut("{id:int}")]
    [RequirePrivilege("QUOTATIONS", PrivilegeAction.Edit)]
    public async Task<ActionResult<QuotationDetailDto>> Update(int id, [FromBody] SaveQuotationRequest request)
    {
        var quot = await _db.Quotations
            .Include(q => q.Items)
            .FirstOrDefaultAsync(q => q.QuotationId == id);
        if (quot == null) return NotFound();

        if (quot.Status == "INVOICED")
            return BadRequest(new { message = "Invoiced quotations cannot be modified." });

        var customer = await _db.Customers.FindAsync(request.CustomerId);
        if (customer == null) return BadRequest(new { message = "Customer not found." });

        var company = await _db.CompanyProfiles.FirstOrDefaultAsync();
        var totals = BillingCalculationService.CalculateTotals(
            request.Items.Select(i => new LineCalculationInput(i.Sq, i.Qty, i.Rate, i.GstPercent)),
            request.DiscountAmount,
            company?.StateCode,
            customer.StateCode);

        quot.QuotDate = request.QuotDate;
        quot.ValidUntil = request.ValidUntil;
        quot.CustomerId = request.CustomerId;
        quot.SubTotal = totals.SubTotal;
        quot.DiscountAmount = totals.DiscountAmount;
        quot.CgstAmount = totals.CgstAmount;
        quot.SgstAmount = totals.SgstAmount;
        quot.IgstAmount = totals.IgstAmount;
        quot.RoundOff = totals.RoundOff;
        quot.TotalAmount = totals.TotalAmount;
        quot.Notes = request.Notes;
        if (!string.IsNullOrWhiteSpace(request.Status))
            quot.Status = request.Status.Trim().ToUpperInvariant();

        foreach (var existing in quot.Items)
            existing.IsDeleted = true;

        for (int i = 0; i < request.Items.Count; i++)
        {
            var line = request.Items[i];
            quot.Items.Add(new QuotationItem
            {
                SNo = line.SNo > 0 ? line.SNo : i + 1,
                ItemId = line.ItemId,
                Material = line.Material.Trim(),
                Size = line.Size?.Trim(),
                Sq = line.Sq,
                Qty = line.Qty,
                Rate = line.Rate,
                GstPercent = line.GstPercent,
                Amount = totals.LineAmounts[i]
            });
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Quotations", quot.QuotationId.ToString(), $"Updated quotation {quot.QuotNo}.");

        var updated = await _db.Quotations
            .Include(q => q.Customer)
            .Include(q => q.Items)
            .FirstAsync(q => q.QuotationId == id);
        return Ok(updated.ToDetailDto());
    }

    [HttpPatch("{id:int}/status")]
    [RequirePrivilege("QUOTATIONS", PrivilegeAction.Edit)]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateQuotationStatusRequest request)
    {
        var quot = await _db.Quotations.FindAsync(id);
        if (quot == null) return NotFound();

        var allowed = new[] { "DRAFT", "SENT", "APPROVED", "REJECTED", "INVOICED" };
        var nextStatus = request.Status.Trim().ToUpperInvariant();
        if (!allowed.Contains(nextStatus))
            return BadRequest(new { message = "Invalid quotation status." });

        quot.Status = nextStatus;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Quotations", quot.QuotationId.ToString(), $"Changed quotation {quot.QuotNo} status to {nextStatus}.");

        return Ok(new { quot.QuotationId, quot.Status });
    }

    [HttpPost("{id:int}/convert-to-invoice")]
    [RequirePrivilege("INVOICES", PrivilegeAction.Add)]
    public async Task<ActionResult<InvoiceDetailDto>> ConvertToInvoice(int id, [FromBody] ConvertToInvoiceRequest? request)
    {
        var quot = await _db.Quotations
            .Include(q => q.Customer)
            .Include(q => q.Items)
            .ThenInclude(qi => qi.Item)
            .FirstOrDefaultAsync(q => q.QuotationId == id);

        if (quot == null) return NotFound();

        var existingInv = await _db.Invoices.FirstOrDefaultAsync(i => i.QuotationId == id && i.Status == "ACTIVE");
        if (existingInv != null)
            return BadRequest(new { message = $"Quotation already converted to Invoice {existingInv.InvoiceNo}." });

        var invoiceDate = request?.InvoiceDate ?? DateOnly.FromDateTime(DateTime.Today);
        var dueDate = request?.DueDate ?? invoiceDate.AddDays(15);

        await using var tx = await _db.Database.BeginTransactionAsync();

        var invoiceNo = await _docNumbers.NextNumberAsync("INVOICE", invoiceDate);
        var invoice = new Invoice
        {
            InvoiceNo = invoiceNo,
            InvoiceDate = invoiceDate,
            DueDate = dueDate,
            QuotationId = quot.QuotationId,
            CustomerId = quot.CustomerId,
            SubTotal = quot.SubTotal,
            DiscountAmount = quot.DiscountAmount,
            CgstAmount = quot.CgstAmount,
            SgstAmount = quot.SgstAmount,
            IgstAmount = quot.IgstAmount,
            RoundOff = quot.RoundOff,
            TotalAmount = quot.TotalAmount,
            PaidAmount = 0m,
            Notes = request?.Notes ?? quot.Notes,
            PaymentStatus = "UNPAID",
            Status = "ACTIVE"
        };

        foreach (var qi in quot.Items.OrderBy(i => i.SNo))
        {
            invoice.Items.Add(new InvoiceItem
            {
                SNo = qi.SNo,
                ItemId = qi.ItemId,
                Material = qi.Material,
                HsnCode = qi.Item?.HsnCode,
                Size = qi.Size,
                Sq = qi.Sq,
                Qty = qi.Qty,
                Rate = qi.Rate,
                GstPercent = qi.GstPercent,
                Amount = qi.Amount
            });
        }

        quot.Status = "INVOICED";
        _db.Invoices.Add(invoice);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _audit.LogAsync("CREATE", "Invoices", invoice.InvoiceId.ToString(), $"Converted quotation {quot.QuotNo} to invoice {invoice.InvoiceNo}.");

        var created = await _db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Quotation)
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstAsync(i => i.InvoiceId == invoice.InvoiceId);

        return Ok(created.ToDetailDto());
    }

    [HttpPost("{id:int}/log-print")]
    [RequirePrivilege("QUOTATIONS", PrivilegeAction.Print)]
    public async Task<IActionResult> LogPrint(int id)
    {
        var quot = await _db.Quotations.FindAsync(id);
        if (quot == null) return NotFound();

        await _audit.LogAsync("PRINT", "Quotations", quot.QuotationId.ToString(), $"Printed quotation {quot.QuotNo}.");
        return Ok();
    }

    [HttpDelete("{id:int}")]
    [RequirePrivilege("QUOTATIONS", PrivilegeAction.Delete)]
    public async Task<IActionResult> Delete(int id)
    {
        var quot = await _db.Quotations.Include(q => q.Items).FirstOrDefaultAsync(q => q.QuotationId == id);
        if (quot == null) return NotFound();

        if (quot.Status == "INVOICED" && !_currentUser.IsAdmin)
            return BadRequest(new { message = "Cannot delete an invoiced quotation." });

        quot.IsDeleted = true;
        foreach (var item in quot.Items) item.IsDeleted = true;

        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "Quotations", quot.QuotationId.ToString(), $"Deleted quotation {quot.QuotNo}.");

        return NoContent();
    }
}
