using Domain.Enums;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web.Security;

namespace Web.Controllers.Api;

[Authorize]
[ApiController]
[Route("api/v1/mobile/correspondence")]
public class MobileCorrespondenceController(CorrespondenceDbContext db) : ControllerBase
{
    public sealed record MobileScanRequest(string? Code, string? Token, string? Scope);

    [HttpGet("inbox")]
    [RequireFunction(CorrespondenceFunctions.MyInbox)]
    public async Task<IActionResult> GetInbox(int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        page = page < 1 ? 1 : page;
        pageSize = pageSize < 1 ? 20 : Math.Min(pageSize, 100);

        var empCode = GetCurrentEmployeeCode();

        var query = db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .Where(c => c.CurrentAssignedEmpCode == empCode && c.Status != CorrespondenceStatus.Closed);

        var totalCount = await query.CountAsync(ct);
        var items = await query
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.DueDate ?? DateTime.MaxValue)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.ReferenceNumber,
                c.ExternalReferenceNumber,
                Direction = c.Direction.ToString(),
                Status = c.Status.ToString(),
                Priority = c.Priority.ToString(),
                Classification = c.Classification.ToString(),
                c.SubjectAr,
                OrganizationNameAr = c.ExternalOrganization != null ? c.ExternalOrganization.NameAr : null,
                c.DueDate,
                c.CreatedAt
            })
            .ToListAsync(ct);

        return Ok(new { page, pageSize, totalCount, items });
    }

    [HttpGet("{id:int}")]
    [RequireFunction(CorrespondenceFunctions.Details)]
    public async Task<IActionResult> GetDetails(int id, CancellationToken ct = default)
    {
        var item = await db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (item is null)
            return NotFound();

        var attachments = await db.CorrespondenceAttachments
            .AsNoTracking()
            .Where(a => a.CorrespondenceId == id)
            .OrderByDescending(a => a.UploadedAt)
            .Select(a => new
            {
                a.Id,
                a.OriginalFileName,
                a.ContentType,
                a.FileSizeBytes,
                a.AttachmentRole,
                a.Version,
                a.UploadedAt
            })
            .ToListAsync(ct);

        var latestInsight = await db.CorrespondenceAiInsights
            .AsNoTracking()
            .Where(x => x.CorrespondenceId == id)
            .OrderByDescending(x => x.CreatedAtUtc)
            .Select(x => new
            {
                x.Id,
                x.SummaryAr,
                x.ExecutiveBriefAr,
                x.SuggestedClassification,
                x.SuggestedPriority,
                x.DraftReplyAr,
                x.CreatedAtUtc
            })
            .FirstOrDefaultAsync(ct);

        return Ok(new
        {
            item.Id,
            item.ReferenceNumber,
            item.ExternalReferenceNumber,
            Direction = item.Direction.ToString(),
            Status = item.Status.ToString(),
            Priority = item.Priority.ToString(),
            Classification = item.Classification.ToString(),
            item.SubjectAr,
            item.SubjectEn,
            item.SubjectFr,
            item.Summary,
            item.DueDate,
            item.CreatedAt,
            OrganizationNameAr = item.ExternalOrganization?.NameAr,
            Attachments = attachments,
            LatestAiInsight = latestInsight
        });
    }

    [HttpPost("scan")]
    [RequireFunction(CorrespondenceFunctions.ScanLookup)]
    public async Task<IActionResult> Scan([FromBody] MobileScanRequest request, CancellationToken ct = default)
    {
        var raw = (request.Code ?? request.Token)?.Trim();
        if (string.IsNullOrWhiteSpace(raw))
            return BadRequest(new { found = false, message = "Code or token is required." });

        var extractedCode = raw;
        var match = System.Text.RegularExpressions.Regex.Match(
            raw,
            @"CODE:([^|]+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

        if (match.Success && !string.IsNullOrWhiteSpace(match.Groups[1].Value))
            extractedCode = match.Groups[1].Value.Trim();

        var correspondence = await db.Correspondences
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.ReferenceNumber == extractedCode ||
                (!string.IsNullOrWhiteSpace(request.Token) && c.VerificationQrToken == request.Token.Trim()) ||
                c.VerificationQrToken == raw ||
                c.ExternalReferenceNumber == extractedCode, ct);

        if (correspondence is null)
            return NotFound(new { found = false, code = extractedCode });

        var empCode = GetCurrentEmployeeCode();

        db.CorrespondenceAuditLogs.Add(new Domain.Entities.CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = empCode,
            Action = "MobileQrScanned",
            Details = $"Mobile scan ({request.Scope ?? correspondence.Direction.ToString()}): {correspondence.ReferenceNumber}",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        return Ok(new
        {
            found = true,
            correspondence.Id,
            correspondence.ReferenceNumber,
            correspondence.ExternalReferenceNumber,
            Direction = correspondence.Direction.ToString(),
            Status = correspondence.Status.ToString(),
            correspondence.SubjectAr
        });
    }

    [HttpPost("{id:int}/confirm-receipt")]
    [RequireFunction(CorrespondenceFunctions.ConfirmReceipt)]
    public async Task<IActionResult> ConfirmReceipt(int id, CancellationToken ct = default)
    {
        var correspondence = await db.Correspondences.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (correspondence is null)
            return NotFound(new { success = false, message = "Correspondence not found." });

        var empCode = GetCurrentEmployeeCode();
        correspondence.CurrentAssignedEmpCode = empCode;

        if (correspondence.Status is CorrespondenceStatus.Registered or CorrespondenceStatus.Dispatched)
            correspondence.Status = CorrespondenceStatus.InProgress;

        db.CorrespondenceAuditLogs.Add(new Domain.Entities.CorrespondenceAuditLog
        {
            CorrespondenceId = correspondence.Id,
            EmpCode = empCode,
            Action = "MobileReceiptConfirmed",
            Details = $"Receipt confirmed via mobile ({correspondence.ReferenceNumber}) - Status: {correspondence.Status}",
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            Timestamp = DateTime.UtcNow
        });

        await db.SaveChangesAsync(ct);

        return Ok(new { success = true, status = correspondence.Status.ToString() });
    }

    [HttpGet("tasks")]
    [RequireFunction(CorrespondenceFunctions.TasksIndex)]
    public async Task<IActionResult> GetMyTasks(CancellationToken ct = default)
    {
        var empCode = GetCurrentEmployeeCode();

        var tasks = await db.CorrespondenceTasks
            .AsNoTracking()
            .Where(t => t.AssignedToEmpCode == empCode && t.Status != "Completed")
            .OrderBy(t => t.DueDate ?? DateTime.MaxValue)
            .ThenByDescending(t => t.CreatedAtUtc)
            .Select(t => new
            {
                t.Id,
                t.Title,
                t.CorrespondenceId,
                Priority = t.Priority.ToString(),
                t.Status,
                t.DueDate,
                t.CreatedAtUtc
            })
            .ToListAsync(ct);

        return Ok(tasks);
    }

    private int GetCurrentEmployeeCode()
    {
        var claimValue = User.FindFirst("EmpCode")?.Value;
        return int.TryParse(claimValue, out var empCode) && empCode > 0
            ? empCode
            : throw new UnauthorizedAccessException("EmpCode claim is missing for the signed-in user.");
    }
}