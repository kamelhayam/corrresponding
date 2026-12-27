using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Web.Controllers;

[Authorize]
public class ChatController(
    CorrespondenceDbContext db,
    IOrganizationDirectoryService directoryService) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int? peerEmpCode, CancellationToken ct = default)
    {
        var employees = await directoryService.GetActiveEmployeesAsync(ct);
        ViewBag.Employees = employees;
        ViewBag.SelectedPeerEmpCode = peerEmpCode;
        return View();
    }

    [HttpGet]
    public async Task<IActionResult> History(int peerEmpCode, CancellationToken ct = default)
    {
        var claimVal = User.FindFirst("EmpCode")?.Value;
        if (!int.TryParse(claimVal, out var currentEmpCode) || currentEmpCode <= 0)
            return Unauthorized();

        var messages = await db.ChatMessages
            .AsNoTracking()
            .Where(m =>
                (m.SenderEmpCode == currentEmpCode && m.ReceiverEmpCode == peerEmpCode) ||
                (m.SenderEmpCode == peerEmpCode && m.ReceiverEmpCode == currentEmpCode))
            .OrderBy(m => m.SentAtUtc)
            .Take(100)
            .ToListAsync(ct);

        return Json(messages);
    }


    [HttpGet]
    public async Task<IActionResult> UnreadCounts(CancellationToken ct = default)
    {
        var claimVal = User.FindFirst("EmpCode")?.Value;
        if (!int.TryParse(claimVal, out var currentEmpCode) || currentEmpCode <= 0)
            return Unauthorized();

        var counts = await db.ChatMessages
            .AsNoTracking()
            .Where(m => m.ReceiverEmpCode == currentEmpCode && m.ReadAtUtc == null)
            .GroupBy(m => m.SenderEmpCode)
            .Select(g => new { SenderEmpCode = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        return Json(counts);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int peerEmpCode, CancellationToken ct = default)
    {
        var claimVal = User.FindFirst("EmpCode")?.Value;
        if (!int.TryParse(claimVal, out var currentEmpCode) || currentEmpCode <= 0)
            return Unauthorized();

        await db.ChatMessages
            .Where(m => m.SenderEmpCode == peerEmpCode && m.ReceiverEmpCode == currentEmpCode && m.ReadAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.ReadAtUtc, DateTime.UtcNow), ct);

        return Ok();
    }


}