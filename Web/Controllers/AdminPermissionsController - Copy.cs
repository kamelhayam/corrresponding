using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Data;
using Web.Data;
using Web.Security;
namespace Web.Controllers;

public sealed class ManageUserFunctionsVmس
{
    public int SelectedEmpCode { get; set; }
    public List<int> SelectedEmpCodes { get; set; } = [];
    public bool SelectAllEmployees { get; set; }
    public List<string> SelectedFunctions { get; set; } = [];
    public List<EmployeeadminDropdownItem> Employees { get; set; } = [];
    public PermissionAuditSummary? AuditSummary { get; set; }
    public List<UserPermissionOverviewRow> UsersOverview { get; set; } = [];
    public CreateAdminUserVm NewUser { get; set; } = new();
    public HashSet<int> AdminEmpCodes { get; set; } = [];

}
public sealed record UserPermissionOverviewRowس(
    int EmpCode,
    string FullNameAr,
    int PermissionsCount,
    List<string> FunctionTitlesAr,
    int? LastGrantedByEmpCode,
    DateTime? LastGrantedAtUtc);
public sealed class CreateAdminUserVmس
{
    public int EmpCode { get; set; }
    public string? FullNameAr { get; set; }
    public string? Email { get; set; }
    public string Password { get; set; } = string.Empty;
    public bool MakeAdmin { get; set; }
}

public sealed class ToggleAdminRoleVmس
{
    public int EmpCode { get; set; }
    public bool IsAdmin { get; set; }
}

public sealed record EmployeeadminDropdownItemس(int EmpCode, string FullNameAr, int? DepartmentId, string Email);
public sealed record DepartmentسadminDropdownItem(int DeptId, string DeptName);

[Authorize(Roles = AppRoles.Admin)]
public class AdminPermissionsسController(
    CorrespondenceDbContext db,
    IConfiguration configuration,
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole> roleManager) : Controller
{
    private readonly string _aradoConnectionString =
        configuration.GetConnectionString("aradositeConnection")
        ?? configuration["aradositeConnection"]
        ?? throw new InvalidOperationException("Connection string 'aradositeConnection' was not found.");



    private IdentityDbContext<AppUser> CreateIdentityDbContext()
    {
        var connStr = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection is missing.");

        var options = new DbContextOptionsBuilder<IdentityDbContext<AppUser>>()
            .UseSqlServer(connStr)
            .Options;

        return new IdentityDbContext<AppUser>(options);
    }

    [HttpGet]
    public async Task<IActionResult> UserFunctions(int? empCode, bool adminOnly = false, CancellationToken ct = default)
    {
        var employees = await LoadEmployeesAsync(ct);
        var adminEmpCodes = await LoadAdminEmpCodesAsync(ct);

        var overview = await LoadUsersOverviewAsync(employees, ct);
        if (adminOnly)
        {
            overview = overview
                .Where(u => adminEmpCodes.Contains(u.EmpCode))
                .ToList();
        }

        var candidateEmployees = adminOnly
            ? employees.Where(e => adminEmpCodes.Contains(e.EmpCode)).ToList()
            : employees;

        var selectedEmp = empCode is > 0 && candidateEmployees.Any(e => e.EmpCode == empCode.Value)
            ? empCode.Value
            : candidateEmployees.FirstOrDefault()?.EmpCode ?? 0;

        List<string> granted = [];
        PermissionAuditSummary? auditSummary = null;

        if (selectedEmp > 0)
        {
            var rows = await db.Set<UserFunctionPermission>()
                .AsNoTracking()
                .Where(p => p.EmpCode == selectedEmp)
                .ToListAsync(ct);

            granted = rows.Select(r => r.FunctionKey).Distinct().ToList();

            if (rows.Count > 0)
            {
                var latest = rows.OrderByDescending(r => r.GrantedAtUtc).First();
                auditSummary = new PermissionAuditSummary(
                    latest.GrantedByEmpCode,
                    latest.GrantedAtUtc,
                    rows.Count);
            }
        }

        ViewBag.AdminOnly = adminOnly;

        return View(new ManageUserFunctionsVm
        {
            SelectedEmpCode = selectedEmp,
            SelectedFunctions = granted,
            Employees = candidateEmployees,
            AuditSummary = auditSummary,
            UsersOverview = overview,
            AdminEmpCodes= adminEmpCodes
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUser(int empCode, CancellationToken ct = default)
    {
        if (empCode <= 0)
        {
            TempData["ErrorMessage"] = "كود الموظف غير صالح.";
            return RedirectToAction(nameof(UserFunctions));
        }

        var currentAdminEmpCode = int.TryParse(User.FindFirst("EmpCode")?.Value, out var currentCode) ? currentCode : 0;
        if (empCode == currentAdminEmpCode)
        {
            TempData["ErrorMessage"] = "لا يمكنك حذف حسابك الحالي أثناء تسجيل الدخول.";
            return RedirectToAction(nameof(UserFunctions), new { empCode });
        }

        var user = await FindUserByEmpCodeAsync(empCode, ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var perms = await db.Set<UserFunctionPermission>()
            .Where(p => p.EmpCode == empCode)
            .ToListAsync(ct);

        if (perms.Count > 0)
        {
            db.RemoveRange(perms);
            await db.SaveChangesAsync(ct);
        }

        if (user is not null)
        {
            var deleteResult = await userManager.DeleteAsync(user);
            if (!deleteResult.Succeeded)
            {
                await tx.RollbackAsync(ct);
                TempData["ErrorMessage"] = "تعذر حذف المستخدم: " +
                    string.Join(" | ", deleteResult.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(UserFunctions), new { empCode });
            }
        }

        await tx.CommitAsync(ct);

        TempData["SuccessMessage"] = $"تم حذف المستخدم ({empCode}) وإزالة صلاحياته بنجاح.";
        return RedirectToAction(nameof(UserFunctions));
    }

    private async Task<HashSet<int>> LoadAdminEmpCodesAsync(CancellationToken ct)
    {
        var admins = await userManager.GetUsersInRoleAsync(AppRoles.Admin);
        var codes = new HashSet<int>();

        foreach (var admin in admins)
        {
            if (admin.EmpCode > 0)
            {
                codes.Add(admin.EmpCode);
                continue;
            }

            var claims = await userManager.GetClaimsAsync(admin);
            var claimVal = claims.FirstOrDefault(c => c.Type == "EmpCode")?.Value;
            if (int.TryParse(claimVal, out var claimCode) && claimCode > 0)
            {
                codes.Add(claimCode);
                continue;
            }

            if (int.TryParse(admin.UserName, out var userCode) && userCode > 0)
            {
                codes.Add(userCode);
            }
        }

        return codes;
    }





    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(ManageUserFunctionsVm vm, CancellationToken ct = default)
    {
        var input = vm.NewUser;
        var empCodeStr = input.EmpCode.ToString();
        var normalizedEmail = input.Email?.Trim();

        if (input.EmpCode <= 0 || string.IsNullOrWhiteSpace(input.Password))
        {
            TempData["ErrorMessage"] = "يرجى إدخال كود موظف صحيح وكلمة مرور.";
            return RedirectToAction(nameof(UserFunctions),
                new { empCode = input.EmpCode > 0 ? (int?)input.EmpCode : null });
        }

        if (string.IsNullOrWhiteSpace(normalizedEmail))
        {
            TempData["ErrorMessage"] = "يجب كتابة البريد الإلكتروني للموظف.";
            return RedirectToAction(nameof(UserFunctions), new { empCode = input.EmpCode });
        }

        // فحص التكرار بالـ EmpCode / Claim / UserName / Email
        var existingByEmp = await FindUserByEmpCodeAsync(input.EmpCode, ct);
        if (existingByEmp is not null)
        {
            TempData["ErrorMessage"] = $"المستخدم بكود ({input.EmpCode}) موجود بالفعل.";
            return RedirectToAction(nameof(UserFunctions), new { empCode = input.EmpCode });
        }

        var existingByEmail = await userManager.FindByEmailAsync(normalizedEmail);
        if (existingByEmail is not null)
        {
            TempData["ErrorMessage"] = $"البريد الإلكتروني ({normalizedEmail}) مستخدم بالفعل.";
            return RedirectToAction(nameof(UserFunctions), new { empCode = input.EmpCode });
        }

        var user = new AppUser
        {
            UserName = normalizedEmail,
            EmpCode = input.EmpCode,
            Email = normalizedEmail,
            EmailConfirmed = true
        };

        var createResult = await userManager.CreateAsync(user, input.Password);
        if (!createResult.Succeeded)
        {
            TempData["ErrorMessage"] = "تعذر إنشاء المستخدم: " +
                string.Join(" | ", createResult.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(UserFunctions), new { empCode = input.EmpCode });
        }

        await userManager.AddClaimAsync(user, new System.Security.Claims.Claim("EmpCode", empCodeStr));

        if (input.MakeAdmin)
        {
            if (!await roleManager.RoleExistsAsync(AppRoles.Admin))
                await roleManager.CreateAsync(new IdentityRole(AppRoles.Admin));

            var roleResult = await userManager.AddToRoleAsync(user, AppRoles.Admin);
            if (!roleResult.Succeeded)
            {
                TempData["ErrorMessage"] = "تم إنشاء الحساب ولكن تعذر منحه دور Admin: " +
                    string.Join(" | ", roleResult.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(UserFunctions), new { empCode = input.EmpCode });
            }

            await userManager.UpdateSecurityStampAsync(user);
        }

        TempData["SuccessMessage"] = input.MakeAdmin
            ? $"تم إنشاء المستخدم ({input.EmpCode}) ومنحه صلاحية Admin بنجاح."
            : $"تم إنشاء المستخدم ({input.EmpCode}) بنجاح.";

        return RedirectToAction(nameof(UserFunctions), new { empCode = input.EmpCode });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetAdminRole(int empCode, bool makeAdmin, CancellationToken ct = default)
    {
        if (empCode <= 0)
        {
            TempData["ErrorMessage"] = "كود الموظف غير صالح.";
            return RedirectToAction(nameof(UserFunctions));
        }

        var user = await FindUserByEmpCodeAsync(empCode, ct);
        if (user is null)
        {
            TempData["ErrorMessage"] = $"لا يوجد حساب Identity مسجل للموظف ({empCode}). أنشئه أولاً من قسم إضافة مستخدم.";
            return RedirectToAction(nameof(UserFunctions), new { empCode });
        }

        var currentAdminEmpCode = int.TryParse(User.FindFirst("EmpCode")?.Value, out var currentCode) ? currentCode : 0;
        if (!makeAdmin && empCode == currentAdminEmpCode)
        {
            TempData["ErrorMessage"] = "لا يمكنك سحب صلاحية Admin من حسابك الحالي.";
            return RedirectToAction(nameof(UserFunctions), new { empCode });
        }

        await using var authDb = CreateIdentityDbContext();

        var normalizedAdmin = roleManager.NormalizeKey(AppRoles.Admin) ?? AppRoles.Admin.ToUpperInvariant();

        var adminRole = await authDb.Roles
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.NormalizedName == normalizedAdmin || r.Name == AppRoles.Admin, ct);

        if (adminRole is null)
        {
            var createRoleRes = await roleManager.CreateAsync(new IdentityRole(AppRoles.Admin));
            if (!createRoleRes.Succeeded)
            {
                TempData["ErrorMessage"] = "تعذر إنشاء دور Admin: " +
                    string.Join(" | ", createRoleRes.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(UserFunctions), new { empCode });
            }

            adminRole = await authDb.Roles
                .AsNoTracking()
                .FirstOrDefaultAsync(r => r.NormalizedName == normalizedAdmin || r.Name == AppRoles.Admin, ct);
        }

        if (adminRole is null)
        {
            TempData["ErrorMessage"] = "تعذر العثور على دور Admin بعد إنشائه.";
            return RedirectToAction(nameof(UserFunctions), new { empCode });
        }

        var alreadyHasRole = await authDb.UserRoles
            .AsNoTracking()
            .AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == adminRole.Id, ct);

        if (makeAdmin)
        {
            if (alreadyHasRole)
            {
                TempData["SuccessMessage"] = $"الموظف ({empCode}) يمتلك صلاحية Admin بالفعل.";
                return RedirectToAction(nameof(UserFunctions), new { empCode });
            }

            var addRes = await userManager.AddToRoleAsync(user, adminRole.Name ?? AppRoles.Admin);
            if (!addRes.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(" | ", addRes.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(UserFunctions), new { empCode });
            }

            await userManager.UpdateSecurityStampAsync(user);
            TempData["SuccessMessage"] = $"تمت ترقية الموظف ({empCode}) إلى Admin.";
        }
        else
        {
            if (!alreadyHasRole)
            {
                TempData["SuccessMessage"] = $"الموظف ({empCode}) لا يمتلك صلاحية Admin بالفعل.";
                return RedirectToAction(nameof(UserFunctions), new { empCode });
            }

            var remRes = await userManager.RemoveFromRoleAsync(user, adminRole.Name ?? AppRoles.Admin);
            if (!remRes.Succeeded)
            {
                TempData["ErrorMessage"] = string.Join(" | ", remRes.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(UserFunctions), new { empCode });
            }

            await userManager.UpdateSecurityStampAsync(user);
            TempData["SuccessMessage"] = $"تم سحب صلاحية Admin من الموظف ({empCode}).";
        }

        return RedirectToAction(nameof(UserFunctions), new { empCode });
    }


    private async Task<List<UserPermissionOverviewRow>> LoadUsersOverviewAsync(
    List<EmployeeadminDropdownItem> employees,
    CancellationToken ct)
    {
        var titleMap = CorrespondenceFunctions.All.ToDictionary(x => x.Key, x => x.TitleAr);
        var empNameMap = employees.ToDictionary(e => e.EmpCode, e => e.FullNameAr);

        var allPermissions = await db.Set<UserFunctionPermission>()
            .AsNoTracking()
            .ToListAsync(ct);

        var grouped = allPermissions
            .GroupBy(p => p.EmpCode)
            .Select(g =>
            {
                var keys = g.Select(x => x.FunctionKey).Distinct().ToList();
                var titles = keys
                    .Select(k => titleMap.TryGetValue(k, out var title) ? title : k)
                    .OrderBy(t => t)
                    .ToList();

                var latest = g.OrderByDescending(x => x.GrantedAtUtc).First();

                return new UserPermissionOverviewRow(
                    EmpCode: g.Key,
                    FullNameAr: empNameMap.TryGetValue(g.Key, out var name) ? name : $"موظف #{g.Key}",
                    PermissionsCount: keys.Count,
                    FunctionTitlesAr: titles,
                    LastGrantedByEmpCode: latest.GrantedByEmpCode,
                    LastGrantedAtUtc: latest.GrantedAtUtc);
            })
            .OrderByDescending(x => x.PermissionsCount)
            .ThenBy(x => x.FullNameAr)
            .ToList();

        return grouped;
    }
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveUserFunctions(ManageUserFunctionsVm vm, CancellationToken ct = default)
    {
        var employees = await LoadEmployeesAsync(ct);

        List<int> targetEmpCodes = vm.SelectAllEmployees
            ? employees.Select(e => e.EmpCode).Distinct().ToList()
            : (vm.SelectedEmpCodes ?? []).Where(c => c > 0).Distinct().ToList();

        if (targetEmpCodes.Count == 0 && vm.SelectedEmpCode > 0)
            targetEmpCodes = [vm.SelectedEmpCode];

        if (targetEmpCodes.Count == 0)
        {
            ModelState.AddModelError(nameof(vm.SelectedEmpCodes), "يرجى اختيار موظف واحد على الأقل أو تحديد كل الموظفين.");
            vm.Employees = employees;
            return View("UserFunctions", vm);
        }

        var validMap = CorrespondenceFunctions.All.ToDictionary(x => x.Key, x => x.RoleName);
        var chosenKeys = (vm.SelectedFunctions ?? [])
            .Where(validMap.ContainsKey)
            .Distinct()
            .ToList();

        var adminEmpCode = int.TryParse(User.FindFirst("EmpCode")?.Value, out var code) ? code : 0;
        var nowUtc = DateTime.UtcNow;

        var existingRowsAll = await db.Set<UserFunctionPermission>()
            .Where(p => targetEmpCodes.Contains(p.EmpCode))
            .ToListAsync(ct);

        var oldKeysByEmp = existingRowsAll
            .GroupBy(p => p.EmpCode)
            .ToDictionary(g => g.Key, g => g.Select(x => x.FunctionKey).ToHashSet());

        db.Set<UserFunctionPermission>().RemoveRange(existingRowsAll);

        foreach (var empCode in targetEmpCodes)
        {
            foreach (var key in chosenKeys)
            {
                db.Set<UserFunctionPermission>().Add(new UserFunctionPermission
                {
                    EmpCode = empCode,
                    FunctionKey = key,
                    GrantedByEmpCode = adminEmpCode,
                    GrantedAtUtc = nowUtc
                });
            }
        }

        await db.SaveChangesAsync(ct);

        var roleWarnings = new List<string>();

        foreach (var empCode in targetEmpCodes)
        {
            var user = await FindUserByEmpCodeAsync(empCode, ct);
            if (user == null) continue;

            var oldKeys = oldKeysByEmp.TryGetValue(empCode, out var set) ? set : [];
            var syncError = await SyncUserFunctionRolesAsync(user, oldKeys, chosenKeys, validMap);
            if (!string.IsNullOrWhiteSpace(syncError))
                roleWarnings.Add($"{empCode}: {syncError}");
        }

        if (roleWarnings.Count > 0)
            TempData["ErrorMessage"] = string.Join(" | ", roleWarnings.Take(5));

        TempData["SuccessMessage"] = $"تم حفظ الصلاحيات لعدد ({targetEmpCodes.Count}) موظف بنجاح.";
        return RedirectToAction(nameof(UserFunctions), new { empCode = targetEmpCodes.First() });
    }
    private async Task<string?> SyncUserFunctionRolesAsync(
        AppUser user,
        HashSet<string> oldKeys,
        List<string> chosenKeys,
        Dictionary<string, string> validMap)
    {
        var currentRoles = (await userManager.GetRolesAsync(user))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var managedOldRoles = oldKeys
            .Select(k => validMap[k])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var chosenRoles = chosenKeys
            .Select(k => validMap[k])
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rolesToRemove = currentRoles
            .Intersect(managedOldRoles)
            .Except(chosenRoles)
            .ToArray();

        if (rolesToRemove.Length > 0)
        {
            var removeResult = await userManager.RemoveFromRolesAsync(user, rolesToRemove);
            if (!removeResult.Succeeded)
            {
                return "تم حفظ الصلاحيات ولكن تعذرت إزالة بعض الأدوار القديمة: " +
                       string.Join(" | ", removeResult.Errors.Select(e => e.Description));
            }

            // إعادة تحميل الكيان بعد التعديل لتحديث ConcurrencyStamp
            user = await userManager.FindByIdAsync(user.Id) ?? user;
            currentRoles = (await userManager.GetRolesAsync(user))
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }

        foreach (var roleName in chosenRoles)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var createRoleResult = await roleManager.CreateAsync(new IdentityRole(roleName));
                if (!createRoleResult.Succeeded)
                {
                    return "تعذر إنشاء الدور الوظيفي: " +
                           string.Join(" | ", createRoleResult.Errors.Select(e => e.Description));
                }
            }

            if (!currentRoles.Contains(roleName))
            {
                var addResult = await userManager.AddToRoleAsync(user, roleName);
                if (!addResult.Succeeded)
                {
                    return "تم حفظ الصلاحيات ولكن تعذرت إضافة بعض الأدوار: " +
                           string.Join(" | ", addResult.Errors.Select(e => e.Description));
                }
            }
        }

        user = await userManager.FindByIdAsync(user.Id) ?? user;
        await userManager.UpdateSecurityStampAsync(user);
        return null;
    }

    private async Task<AppUser?> FindUserByEmpCodeAsync(int empCode, CancellationToken ct)
    {
        var usersWithClaim = await userManager.GetUsersForClaimAsync(
            new System.Security.Claims.Claim("EmpCode", empCode.ToString()));

        return usersWithClaim.FirstOrDefault()
               ?? await userManager.Users.FirstOrDefaultAsync(u => u.UserName == empCode.ToString(), ct);
    }
    private async Task<List<EmployeeadminDropdownItem>> LoadEmployeesAsync(CancellationToken ct)
    {
        var employees = new List<EmployeeadminDropdownItem>();

        const string sql = """
            SELECT
                EMPCODE,
                FULLNAME,
                DeptID,
                Email
            FROM dbo.IntranetEmployees
            WHERE LTRIM(RTRIM(ISNULL(Active, ''))) IN ('Y', '1')
            ORDER BY FULLNAME;
            """;

        await using var conn = new SqlConnection(_aradoConnectionString);
        await using var cmd = new SqlCommand(sql, conn)
        {
            CommandType = CommandType.Text,
            CommandTimeout = 30
        };

        await conn.OpenAsync(ct);
        await using var reader = await cmd.ExecuteReaderAsync(ct);

        int empCodeOrd = reader.GetOrdinal("EMPCODE");
        int fullNameOrd = reader.GetOrdinal("FULLNAME");
        int deptIdOrd = reader.GetOrdinal("DeptID");
        int Email = reader.GetOrdinal("Email");

        while (await reader.ReadAsync(ct))
        {
            int empCode = Convert.ToInt32(reader.GetValue(empCodeOrd));
            string fullName = reader.IsDBNull(fullNameOrd)
                ? string.Empty
                : reader.GetString(fullNameOrd).Trim();
            int? deptId = reader.IsDBNull(deptIdOrd)
                ? null
                : Convert.ToInt32(reader.GetValue(deptIdOrd));
            string Emaill = reader.IsDBNull(Email)
            ? string.Empty
            : reader.GetString(Email).Trim();

            employees.Add(new EmployeeadminDropdownItem(empCode, fullName, deptId, Emaill));
        }

        return employees;
    }
}