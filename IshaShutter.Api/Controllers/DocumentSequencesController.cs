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
[Route("api/document-sequences")]
[Authorize]
public class DocumentSequencesController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IDocumentNumberService _docNumbers;
    private readonly IAuditService _audit;

    public DocumentSequencesController(AppDbContext db, IDocumentNumberService docNumbers, IAuditService audit)
    {
        _db = db;
        _docNumbers = docNumbers;
        _audit = audit;
    }

    [HttpGet("next/{docType}")]
    public async Task<ActionResult<object>> PeekNext(string docType)
    {
        var next = await _docNumbers.PeekNextNumberAsync(docType.ToUpperInvariant());
        return Ok(new { nextNumber = next });
    }

    [HttpGet]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.View)]
    public async Task<ActionResult<List<DocumentSequenceDto>>> GetAll()
    {
        var list = await _db.DocumentSequences
            .AsNoTracking()
            .OrderByDescending(s => s.FinYear)
            .ThenBy(s => s.DocType)
            .Select(s => new DocumentSequenceDto(s.SequenceId, s.DocType, s.Prefix, s.FinYear, s.LastNumber))
            .ToListAsync();
        return Ok(list);
    }

    [HttpPost]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.Add)]
    public async Task<ActionResult<DocumentSequenceDto>> Create([FromBody] SaveDocumentSequenceRequest request)
    {
        var docType = request.DocType.Trim().ToUpperInvariant();
        var finYear = request.FinYear.Trim();

        if (await _db.DocumentSequences.AnyAsync(s => s.DocType == docType && s.FinYear == finYear))
            return BadRequest(new { message = $"Sequence for {docType} ({finYear}) already exists." });

        var seq = new DocumentSequence
        {
            DocType = docType,
            Prefix = request.Prefix.Trim(),
            FinYear = finYear,
            LastNumber = request.LastNumber
        };

        _db.DocumentSequences.Add(seq);
        await _db.SaveChangesAsync();
        await _audit.LogAsync("CREATE", "DocumentSequence", seq.SequenceId.ToString(), $"Created sequence {seq.DocType} {seq.FinYear}.");

        return Ok(new DocumentSequenceDto(seq.SequenceId, seq.DocType, seq.Prefix, seq.FinYear, seq.LastNumber));
    }

    [HttpPut("{id:int}")]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.Edit)]
    public async Task<ActionResult<DocumentSequenceDto>> Update(int id, [FromBody] SaveDocumentSequenceRequest request)
    {
        var seq = await _db.DocumentSequences.FindAsync(id);
        if (seq == null) return NotFound();

        var docType = request.DocType.Trim().ToUpperInvariant();
        var finYear = request.FinYear.Trim();
        if (await _db.DocumentSequences.AnyAsync(s => s.DocType == docType && s.FinYear == finYear && s.SequenceId != id))
            return BadRequest(new { message = $"Sequence for {docType} ({finYear}) already exists." });

        seq.DocType = docType;
        seq.Prefix = request.Prefix.Trim();
        seq.FinYear = finYear;
        seq.LastNumber = request.LastNumber;

        await _db.SaveChangesAsync();
        await _audit.LogAsync("UPDATE", "DocumentSequence", seq.SequenceId.ToString(), $"Updated sequence {seq.DocType} {seq.FinYear}.");

        return Ok(new DocumentSequenceDto(seq.SequenceId, seq.DocType, seq.Prefix, seq.FinYear, seq.LastNumber));
    }

    [HttpDelete("{id:int}")]
    [RequirePrivilege("MASTERS_SETTINGS", PrivilegeAction.Delete)]
    public async Task<IActionResult> Delete(int id)
    {
        var seq = await _db.DocumentSequences.FindAsync(id);
        if (seq == null) return NotFound();

        seq.IsDeleted = true;
        await _db.SaveChangesAsync();
        await _audit.LogAsync("DELETE", "DocumentSequence", seq.SequenceId.ToString(), $"Deleted sequence {seq.DocType} {seq.FinYear}.");

        return NoContent();
    }
}
