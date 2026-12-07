using IshaShutter.Api.Data;
using IshaShutter.Api.DTOs;
using IshaShutter.Api.Security;
using IshaShutter.Api.Services;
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

        var activeInvoices = await _db.Invoices
            .Include(i => i.Customer)
            .Include(i => i.Quotation)
            .Include(i => i.Items)
            .Where(i => i.Status == "ACTIVE")
            .OrderByDescending(i => i.InvoiceDate)
            .ThenByDescending(i => i.InvoiceId)
            .ToListAsync();

        var monthInvoiced = activeInvoices
            .Where(i => i.InvoiceDate >= monthStart)
            .Sum(i => i.TotalAmount);

        var monthCollected = await _db.InvoicePayments
            .Where(p => p.PaymentDate >= monthStart && p.Invoice.Status == "ACTIVE")
            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

        var totalOutstanding = activeInvoices
            .Where(i => i.PaymentStatus != "PAID")
            .Sum(i => i.BalanceAmount);

        var openQuotationsCount = await _db.Quotations
            .CountAsync(q => q.Status == "DRAFT" || q.Status == "SENT" || q.Status == "APPROVED");

        var totalCustomersCount = await _db.Customers.CountAsync(c => c.IsActive);

        var recentInvoices = activeInvoices.Take(5).Select(i => i.ToListDto()).ToList();

        var recentQuotations = await _db.Quotations
            .Include(q => q.Customer)
            .Include(q => q.Items)
            .OrderByDescending(q => q.QuotDate)
            .ThenByDescending(q => q.QuotationId)
            .Take(5)
            .ToListAsync();

        // Last 6 months revenue breakdown
        var sixMonthsAgo = new DateOnly(today.Year, today.Month, 1).AddMonths(-5);
        var paymentsRecent = await _db.InvoicePayments
            .Where(p => p.PaymentDate >= sixMonthsAgo && p.Invoice.Status == "ACTIVE")
            .ToListAsync();

        var monthly = new List<MonthlyRevenueDto>();
        for (int i = 5; i >= 0; i--)
        {
            var m = new DateOnly(today.Year, today.Month, 1).AddMonths(-i);
            var mEnd = m.AddMonths(1);
            var invSum = activeInvoices
                .Where(inv => inv.InvoiceDate >= m && inv.InvoiceDate < mEnd)
                .Sum(inv => inv.TotalAmount);
            var colSum = paymentsRecent
                .Where(p => p.PaymentDate >= m && p.PaymentDate < mEnd)
                .Sum(p => p.Amount);
            monthly.Add(new MonthlyRevenueDto(m.ToString("MMM yyyy"), invSum, colSum));
        }

        return Ok(new DashboardSummaryDto(
            monthInvoiced,
            monthCollected,
            totalOutstanding,
            activeInvoices.Count,
            openQuotationsCount,
            totalCustomersCount,
            recentInvoices,
            recentQuotations.Select(q => q.ToListDto()).ToList(),
            monthly));
    }
}
