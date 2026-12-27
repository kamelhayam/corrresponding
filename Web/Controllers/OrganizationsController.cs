using Domain.Entities;
using Domain.Enums;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Web.Security;

namespace Web.Controllers;
[Authorize]
public class OrganizationsController : Controller
{
    private readonly CorrespondenceDbContext _db;

    public OrganizationsController(CorrespondenceDbContext db)
    {
        _db = db;
    }
    [RequireFunction(CorrespondenceFunctions.OrganizationsIndex)]
    // GET: /Organizations
    public async Task<IActionResult> Index(
        OrganizationCategory? category,
        string? search,
        bool includeInactive = false,
        CancellationToken ct = default)
    {
        var query = _db.ExternalOrganizations
            .AsNoTracking()
            .AsQueryable();

        if (!includeInactive)
            query = query.Where(o => o.IsActive);

        if (category.HasValue)
            query = query.Where(o => o.Category == category.Value);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(o =>
                o.NameAr.Contains(term) ||
                (o.NameEn != null && o.NameEn.Contains(term)) ||
                (o.NameFr != null && o.NameFr.Contains(term)));
        }

        var items = await query
            .OrderBy(o => o.NameAr)
            .ToListAsync(ct);

        ViewBag.Category = category;
        ViewBag.Search = search;
        ViewBag.IncludeInactive = includeInactive;

        return View(items);
    }

    // POST: /Organizations/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.OrganizationsManage)]
    public async Task<IActionResult> Create(ExternalOrganization model, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(model.NameAr))
        {
            TempData["ErrorMessage"] = "اسم الجهة باللغة العربية مطلوب.";
            return RedirectToAction(nameof(Index));
        }

        model.IsActive = true;
        _db.ExternalOrganizations.Add(model);
        await _db.SaveChangesAsync(ct);

        TempData["SuccessMessage"] = "تمت إضافة الجهة الخارجية إلى الدليل بنجاح.";
        return RedirectToAction(nameof(Index));
    }

    // POST: /Organizations/ToggleActive/5
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequireFunction(CorrespondenceFunctions.OrganizationsManage)]
    public async Task<IActionResult> ToggleActive(int id, CancellationToken ct = default)
    {
        var org = await _db.ExternalOrganizations.FirstOrDefaultAsync(o => o.Id == id, ct);
        if (org == null)
            return NotFound();

        org.IsActive = !org.IsActive;
        await _db.SaveChangesAsync(ct);

        TempData["SuccessMessage"] = org.IsActive
            ? "تم تفعيل الجهة في الدليل."
            : "تم تعطيل الجهة في الدليل.";

        return RedirectToAction(nameof(Index));
    }
}