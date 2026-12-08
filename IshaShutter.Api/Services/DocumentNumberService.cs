using IshaShutter.Api.Data;
using IshaShutter.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace IshaShutter.Api.Services;

public interface IDocumentNumberService
{
    string GetCurrentFinYear(DateOnly? date = null);
    Task<string> PeekNextNumberAsync(string docType, DateOnly? date = null);
    Task<string> NextNumberAsync(string docType, DateOnly? date = null);
}

public class DocumentNumberService : IDocumentNumberService
{
    private readonly AppDbContext _db;

    public DocumentNumberService(AppDbContext db)
    {
        _db = db;
    }

    public string GetCurrentFinYear(DateOnly? date = null)
    {
        var d = date ?? DateOnly.FromDateTime(DateTime.Today);
        var startYear = d.Month >= 4 ? d.Year : d.Year - 1;
        var endYearShort = (startYear + 1) % 100;
        return $"{startYear}-{endYearShort:D2}";
    }

    public async Task<string> PeekNextNumberAsync(string docType, DateOnly? date = null)
    {
        var normalizedType = docType.ToUpperInvariant();
        var finYear = GetCurrentFinYear(date);
        var seq = await _db.DocumentSequences
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.DocType == normalizedType && s.FinYear == finYear);

        var prefix = seq?.Prefix ?? (normalizedType == "QUOTATION" ? "EST-" : "INV-");
        var next = (seq?.LastNumber ?? 0) + 1;
        while (await NumberExistsAsync(normalizedType, $"{prefix}{next}"))
        {
            next += 1;
        }
        return $"{prefix}{next}";
    }

    public async Task<string> NextNumberAsync(string docType, DateOnly? date = null)
    {
        var finYear = GetCurrentFinYear(date);
        var normalizedType = docType.ToUpperInvariant();
        var seq = await _db.DocumentSequences
            .FirstOrDefaultAsync(s => s.DocType == normalizedType && s.FinYear == finYear);

        if (seq == null)
        {
            seq = new DocumentSequence
            {
                DocType = normalizedType,
                Prefix = normalizedType == "QUOTATION" ? "EST-" : "INV-",
                FinYear = finYear,
                LastNumber = 0
            };
            _db.DocumentSequences.Add(seq);
        }

        var next = seq.LastNumber + 1;
        while (await NumberExistsAsync(normalizedType, $"{seq.Prefix}{next}"))
        {
            next += 1;
        }

        seq.LastNumber = next;
        await _db.SaveChangesAsync();
        return $"{seq.Prefix}{seq.LastNumber}";
    }

    private Task<bool> NumberExistsAsync(string normalizedType, string candidate) =>
        normalizedType == "QUOTATION"
            ? _db.Quotations.AnyAsync(q => q.QuotNo == candidate)
            : _db.Invoices.AnyAsync(i => i.InvoiceNo == candidate);
}
