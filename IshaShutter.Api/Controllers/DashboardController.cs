using IshaShutter.Api.Data;
using IshaShutter.Api.DTOs;
using IshaShutter.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IshaShutter.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DashboardController : ControllerBase
{
    private readonly AppDbContext _db;

    public DashboardController(AppDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    [RequirePrivilege("DASHBOARD", PrivilegeAction.View)]
    public async Task<ActionResult<DashboardSummaryDto>> GetSummary()
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var sixMonthsAgo = monthStart.AddMonths(-5);

        var activeInvoicesQuery = _db.Invoices.AsNoTracking().Where(i => i.Status == "ACTIVE");

        var monthInvoiced = await activeInvoicesQuery
            .Where(i => i.InvoiceDate >= monthStart)
            .SumAsync(i => (decimal?)i.TotalAmount) ?? 0m;

        var monthCollected = await _db.InvoicePayments.AsNoTracking()
            .Where(p => p.PaymentDate >= monthStart && p.Invoice.Status == "ACTIVE")
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        var totalOutstanding = await activeInvoicesQuery
            .Where(i => i.PaymentStatus != "PAID")
            .SumAsync(i => (decimal?)i.BalanceAmount) ?? 0m;

        var activeInvoicesCount = await activeInvoicesQuery.CountAsync();

        var openQuotationsCount = await _db.Quotations.AsNoTracking()
            .CountAsync(q => q.Status == "DRAFT" || q.Status == "SENT" || q.Status == "APPROVED");

        var monthQuoted = await _db.Quotations.AsNoTracking()
            .Where(q => q.QuotDate >= monthStart && q.Status != "REJECTED")
            .SumAsync(q => (decimal?)q.TotalAmount) ?? 0m;

        var totalCustomersCount = await _db.Customers.AsNoTracking().CountAsync(c => c.IsActive);

        var totalItemsCount = await _db.Items.AsNoTracking().CountAsync(i => i.IsActive);

        var recentInvoices = await activeInvoicesQuery
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.InvoiceId)
            .Take(5)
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

        var recentQuotations = await _db.Quotations.AsNoTracking()
            .OrderByDescending(q => q.QuotDate)
            .ThenByDescending(q => q.QuotationId)
            .Take(5)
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

        var invByMonth = await activeInvoicesQuery
            .Where(i => i.InvoiceDate >= sixMonthsAgo)
            .GroupBy(i => new { i.InvoiceDate.Year, i.InvoiceDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Sum = g.Sum(x => x.TotalAmount) })
            .ToListAsync();

        var payByMonth = await _db.InvoicePayments.AsNoTracking()
            .Where(p => p.PaymentDate >= sixMonthsAgo && p.Invoice.Status == "ACTIVE")
            .GroupBy(p => new { p.PaymentDate.Year, p.PaymentDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Sum = g.Sum(x => x.Amount) })
            .ToListAsync();

        var quotByMonth = await _db.Quotations.AsNoTracking()
            .Where(q => q.QuotDate >= sixMonthsAgo && q.Status != "REJECTED")
            .GroupBy(q => new { q.QuotDate.Year, q.QuotDate.Month })
            .Select(g => new { g.Key.Year, g.Key.Month, Sum = g.Sum(x => x.TotalAmount) })
            .ToListAsync();

        var monthly = new List<MonthlyRevenueDto>();
        for (int i = 5; i >= 0; i--)
        {
            var m = monthStart.AddMonths(-i);
            var invSum = invByMonth.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Sum ?? 0m;
            var colSum = payByMonth.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Sum ?? 0m;
            var quotSum = quotByMonth.FirstOrDefault(x => x.Year == m.Year && x.Month == m.Month)?.Sum ?? 0m;
            monthly.Add(new MonthlyRevenueDto(m.ToString("MMM yyyy"), invSum, colSum, quotSum));
        }

        return Ok(new DashboardSummaryDto(
            monthInvoiced,
            monthCollected,
            totalOutstanding,
            activeInvoicesCount,
            openQuotationsCount,
            totalCustomersCount,
            recentInvoices,
            recentQuotations,
            monthly,
            totalItemsCount,
            monthQuoted));
    }
}
