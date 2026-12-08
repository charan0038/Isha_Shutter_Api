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
public class InvoicesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IDocumentNumberService _docNumbers;
    private readonly IAuditService _audit;

    public InvoicesController(AppDbContext db, IDocumentNumberService docNumbers, IAuditService audit)
    {
        _db = db;
        _docNumbers = docNumbers;
        _audit = audit;
    }

    [HttpGet]
    [RequirePrivilege("INVOICES", PrivilegeAction.View)]
    public async Task<ActionResult<List<InvoiceListDto>>> GetAll(
        [FromQuery] string? search,
        [FromQuery] string? paymentStatus,
        [FromQuery] string? status)
    {
        var query = _db.Invoices.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(paymentStatus) && paymentStatus != "ALL")
            query = query.Where(i => i.PaymentStatus == paymentStatus);

        if (!string.IsNullOrWhiteSpace(status) && status != "ALL")
            query = query.Where(i => i.Status == status);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim();
            query = query.Where(i =>
                i.InvoiceNo.Contains(s) ||
                i.Customer.CustomerName.Contains(s) ||
                i.Customer.Phone.Contains(s));
        }

        var list = await query
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.InvoiceId)
            .Select(i => new InvoiceListDto(
                i.InvoiceId,
                i.InvoiceNo,
                i.InvoiceDate,
                i.DueDate,
                i.QuotationId,
                i.Quotation != null ? i.Quotation.QuotNo : null,
                i.CustomerId,
                i.Customer.CustomerName,
                i.Customer.Phone,
                i.SubTotal,
                i.DiscountAmount,
                i.CgstAmount,
                i.SgstAmount,
                i.IgstAmount,
                i.RoundOff,
                i.TotalAmount,
                i.PaidAmount,
                i.BalanceAmount,
                i.PaymentStatus,
                i.Status,
                i.Items.Count()))
            .ToListAsync();

        return Ok(list);
    }

    [HttpGet("{id:int}")]
    [RequirePrivilege("INVOICES", PrivilegeAction.View)]
    public async Task<ActionResult<InvoiceDetailDto>> GetById(int id)
    {
        var inv = await _db.Invoices
            .AsNoTracking()
            .AsSplitQuery()
            .Include(i => i.Customer)
            .Include(i => i.Quotation)
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.InvoiceId == id);

        if (inv == null) return NotFound();
        return Ok(inv.ToDetailDto());
    }

    [HttpPost]
    [RequirePrivilege("INVOICES", PrivilegeAction.Add)]
    public async Task<ActionResult<InvoiceDetailDto>> Create([FromBody] SaveInvoiceRequest request)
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

        var invoiceNo = string.IsNullOrWhiteSpace(request.InvoiceNo)
            ? await _docNumbers.NextNumberAsync("INVOICE", request.InvoiceDate)
            : request.InvoiceNo.Trim();

        if (await _db.Invoices.AnyAsync(i => i.InvoiceNo == invoiceNo))
            return BadRequest(new { message = $"Invoice number '{invoiceNo}' already exists." });

        var inv = new Invoice
        {
            InvoiceNo = invoiceNo,
            InvoiceDate = request.InvoiceDate,
            DueDate = request.DueDate,
            QuotationId = request.QuotationId,
            CustomerId = request.CustomerId,
            SubTotal = totals.SubTotal,
            DiscountAmount = totals.DiscountAmount,
            CgstAmount = totals.CgstAmount,
            SgstAmount = totals.SgstAmount,
            IgstAmount = totals.IgstAmount,
            RoundOff = totals.RoundOff,
            TotalAmount = totals.TotalAmount,
            PaidAmount = 0m,
            Notes = request.Notes,
            PaymentStatus = "UNPAID",
            Status = "ACTIVE"
        };

        for (int i = 0; i < request.Items.Count; i++)
        {
            var line = request.Items[i];
            inv.Items.Add(new InvoiceItem
            {
                SNo = line.SNo > 0 ? line.SNo : i + 1,
                ItemId = line.ItemId,
                Material = line.Material.Trim(),
                HsnCode = line.HsnCode?.Trim(),
                Size = line.Size?.Trim(),
                Sq = line.Sq,
                Qty = line.Qty,
                Rate = line.Rate,
                GstPercent = line.GstPercent,
                Amount = totals.LineAmounts[i]
            });
        }

        _db.Invoices.Add(inv);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _audit.LogAsync("CREATE", "Invoices", inv.InvoiceId.ToString(), $"Created invoice {inv.InvoiceNo} for {customer.CustomerName} (Total: {inv.TotalAmount:N2}).");

        var created = await _db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Quotation)
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstAsync(i => i.InvoiceId == inv.InvoiceId);

        return CreatedAtAction(nameof(GetById), new { id = inv.InvoiceId }, created.ToDetailDto());
    }

    [HttpPut("{id:int}")]
    [RequirePrivilege("INVOICES", PrivilegeAction.Edit)]
    public async Task<ActionResult<InvoiceDetailDto>> Update(int id, [FromBody] SaveInvoiceRequest request)
    {
        var inv = await _db.Invoices
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.InvoiceId == id);
        if (inv == null) return NotFound();

        if (inv.Status == "CANCELLED")
            return BadRequest(new { message = "Cancelled invoices cannot be edited." });

        var customer = await _db.Customers.FindAsync(request.CustomerId);
        if (customer == null) return BadRequest(new { message = "Customer not found." });

        var company = await _db.CompanyProfiles.FirstOrDefaultAsync();
        var totals = BillingCalculationService.CalculateTotals(
            request.Items.Select(i => new LineCalculationInput(i.Sq, i.Qty, i.Rate, i.GstPercent)),
            request.DiscountAmount,
            company?.StateCode,
            customer.StateCode);

        inv.InvoiceDate = request.InvoiceDate;
        inv.DueDate = request.DueDate;
        inv.CustomerId = request.CustomerId;
        inv.SubTotal = totals.SubTotal;
        inv.DiscountAmount = totals.DiscountAmount;
        inv.CgstAmount = totals.CgstAmount;
        inv.SgstAmount = totals.SgstAmount;
        inv.IgstAmount = totals.IgstAmount;
        inv.RoundOff = totals.RoundOff;
        inv.TotalAmount = totals.TotalAmount;
        inv.Notes = request.Notes;
        inv.PaymentStatus = ComputePaymentStatus(inv.TotalAmount, inv.PaidAmount);

        foreach (var existing in inv.Items)
            existing.IsDeleted = true;

        for (int i = 0; i < request.Items.Count; i++)
        {
            var line = request.Items[i];
            inv.Items.Add(new InvoiceItem
            {
                SNo = line.SNo > 0 ? line.SNo : i + 1,
                ItemId = line.ItemId,
                Material = line.Material.Trim(),
                HsnCode = line.HsnCode?.Trim(),
                Size = line.Size?.Trim(),
                Sq = line.Sq,
                Qty = line.Qty,
                Rate = line.Rate,
                GstPercent = line.GstPercent,
                Amount = totals.LineAmounts[i]
            });
        }

        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Invoices", inv.InvoiceId.ToString(), $"Updated invoice {inv.InvoiceNo}.");

        var updated = await _db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Quotation)
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstAsync(i => i.InvoiceId == id);
        return Ok(updated.ToDetailDto());
    }

    [HttpPost("{id:int}/payments")]
    [RequirePrivilege("INVOICES", PrivilegeAction.Edit)]
    public async Task<ActionResult<InvoiceDetailDto>> AddPayment(int id, [FromBody] AddInvoicePaymentRequest request)
    {
        var inv = await _db.Invoices
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.InvoiceId == id);
        if (inv == null) return NotFound();

        if (inv.Status == "CANCELLED")
            return BadRequest(new { message = "Cannot add payment to a cancelled invoice." });

        var currentBalance = inv.TotalAmount - inv.PaidAmount;
        if (request.Amount > currentBalance + 0.01m)
            return BadRequest(new { message = $"Payment exceeds remaining balance ({currentBalance:N2})." });

        var payment = new InvoicePayment
        {
            InvoiceId = id,
            PaymentDate = request.PaymentDate,
            Amount = Math.Round(request.Amount, 2),
            PaymentMode = request.PaymentMode.Trim().ToUpperInvariant(),
            ReferenceNo = request.ReferenceNo?.Trim(),
            PaymentType = request.PaymentType.Trim().ToUpperInvariant(),
            Remarks = request.Remarks?.Trim()
        };

        _db.InvoicePayments.Add(payment);
        inv.PaidAmount = Math.Round(inv.PaidAmount + payment.Amount, 2);
        inv.PaymentStatus = ComputePaymentStatus(inv.TotalAmount, inv.PaidAmount);

        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "InvoicePayments", payment.PaymentId.ToString(),
            $"Recorded {payment.PaymentType} payment of {payment.Amount:N2} ({payment.PaymentMode}) for invoice {inv.InvoiceNo}.");

        var updated = await _db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Quotation)
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstAsync(i => i.InvoiceId == id);
        return Ok(updated.ToDetailDto());
    }

    [HttpDelete("{id:int}/payments/{paymentId:int}")]
    [RequirePrivilege("INVOICES", PrivilegeAction.Edit)]
    public async Task<ActionResult<InvoiceDetailDto>> DeletePayment(int id, int paymentId)
    {
        var inv = await _db.Invoices
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.InvoiceId == id);
        if (inv == null) return NotFound();

        var payment = inv.Payments.FirstOrDefault(p => p.PaymentId == paymentId);
        if (payment == null) return NotFound();

        payment.IsDeleted = true;
        inv.PaidAmount = Math.Max(0m, Math.Round(inv.Payments.Where(p => p.PaymentId != paymentId && !p.IsDeleted).Sum(p => p.Amount), 2));
        inv.PaymentStatus = ComputePaymentStatus(inv.TotalAmount, inv.PaidAmount);

        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "InvoicePayments", payment.PaymentId.ToString(),
            $"Removed payment of {payment.Amount:N2} from invoice {inv.InvoiceNo}.");

        var updated = await _db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Quotation)
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstAsync(i => i.InvoiceId == id);
        return Ok(updated.ToDetailDto());
    }

    [HttpPatch("{id:int}/cancel")]
    [RequirePrivilege("INVOICES", PrivilegeAction.Edit)]
    public async Task<IActionResult> Cancel(int id)
    {
        var inv = await _db.Invoices.FindAsync(id);
        if (inv == null) return NotFound();

        if (inv.PaidAmount > 0)
            return BadRequest(new { message = "Remove recorded payments before cancelling this invoice." });

        inv.Status = "CANCELLED";
        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "Invoices", inv.InvoiceId.ToString(), $"Cancelled invoice {inv.InvoiceNo}.");

        return Ok(new { inv.InvoiceId, inv.Status });
    }

    [HttpPost("{id:int}/log-print")]
    [RequirePrivilege("INVOICES", PrivilegeAction.Print)]
    public async Task<IActionResult> LogPrint(int id)
    {
        var inv = await _db.Invoices.FindAsync(id);
        if (inv == null) return NotFound();

        await _audit.LogAsync("PRINT", "Invoices", inv.InvoiceId.ToString(), $"Printed invoice {inv.InvoiceNo}.");
        return Ok();
    }

    [HttpDelete("{id:int}")]
    [RequirePrivilege("INVOICES", PrivilegeAction.Delete)]
    public async Task<IActionResult> Delete(int id)
    {
        var inv = await _db.Invoices
            .Include(i => i.Items)
            .Include(i => i.Payments)
            .FirstOrDefaultAsync(i => i.InvoiceId == id);
        if (inv == null) return NotFound();

        if (inv.Payments.Any())
            return BadRequest(new { message = "Cannot delete invoice with recorded payments. Cancel or remove payments first." });

        inv.IsDeleted = true;
        foreach (var item in inv.Items) item.IsDeleted = true;

        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "Invoices", inv.InvoiceId.ToString(), $"Deleted invoice {inv.InvoiceNo}.");

        return NoContent();
    }

    private static string ComputePaymentStatus(decimal totalAmount, decimal paidAmount)
    {
        if (paidAmount <= 0m) return "UNPAID";
        if (paidAmount >= totalAmount) return "PAID";
        return "PARTIAL";
    }
}
