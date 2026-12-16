using Domain.Enums;
using Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Web.Controllers;

public class HomeController : Controller
{
    private readonly CorrespondenceDbContext _db;

    public HomeController(CorrespondenceDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(CancellationToken ct = default)
    {
        ViewBag.TotalCount = await _db.Correspondences.CountAsync(ct);
        ViewBag.PendingApprovalCount = await _db.Correspondences
            .CountAsync(c => c.Status == CorrespondenceStatus.PendingApproval, ct);
        ViewBag.UrgentOpenCount = await _db.Correspondences
            .CountAsync(c => c.Priority >= PriorityLevel.Urgent &&
                             c.Status != CorrespondenceStatus.Closed &&
                             c.Status != CorrespondenceStatus.Dispatched, ct);
        ViewBag.DispatchedCount = await _db.Correspondences
            .CountAsync(c => c.Status == CorrespondenceStatus.Dispatched, ct);

        var recentItems = await _db.Correspondences
            .AsNoTracking()
            .Include(c => c.ExternalOrganization)
            .OrderByDescending(c => c.CreatedAt)
            .Take(10)
            .ToListAsync(ct);

        return View(recentItems);
    }
}