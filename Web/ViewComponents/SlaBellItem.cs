using Infrastructure.Data;
using Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Web.ViewComponents;

public sealed record SlaBellItem(
    long Id,
    long CorrespondenceId,
    string Action,
    string ActionLabel,
    string StatusKey,
    string StatusLabel,
    string Details,
    DateTime TimestampUtc,
    bool IsUnread);

public sealed class SlaNotificationsViewComponent(
    CorrespondenceDbContext db,
    IOrganizationDirectoryService directoryService) : ViewComponent
{
    private static readonly string[] MonitoredActions =
    [
        "SlaBreached",
        "SlaWarning",
        "MeetingScheduled",
        "MeetingTaskCreated",
        "TaskCreated",
        "TaskCompleted",
        "ChatMessageReceived"
    ];

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var ct = HttpContext.RequestAborted;
        var lang = ResolveActiveLang(HttpContext);
        var sinceUtc = DateTime.UtcNow.AddDays(-7);

        var currentEmpCode = TryGetCurrentEmployeeCode(HttpContext);
        var isAdmin = HttpContext.User?.IsInRole("Admin") == true;

        var query = db.CorrespondenceAuditLogs
            .AsNoTracking()
            .Where(x => x.Timestamp >= sinceUtc && MonitoredActions.Contains(x.Action));

        // لأحداث الاجتماعات والمهام نعرض للموظف المعني (أو الأدمن)، بينما SLA يبقى مرئياً للجميع
        if (!isAdmin && currentEmpCode is > 0)
        {
            query = query.Where(x =>
                x.Action == "SlaBreached" ||
                x.Action == "SlaWarning" ||
                x.EmpCode == currentEmpCode.Value);
        }

        var rawItems = await query
            .OrderByDescending(x => x.Timestamp)
            .Take(15)
            .Select(x => new
            {
                x.Id,
                x.CorrespondenceId,
                x.Action,
                x.Details,
                x.Timestamp
            })
            .ToListAsync(ct);

        Dictionary<int, string> deptNames = [];
        try
        {
            var departments = await directoryService.GetActiveDepartmentsAsync(ct);
            deptNames = departments
                .GroupBy(d => d.DeptId)
                .ToDictionary(
                    g => g.Key,
                    g => string.IsNullOrWhiteSpace(g.First().DeptName)
                        ? $"Dept #{g.Key}"
                        : g.First().DeptName.Trim());
        }
        catch
        {
            // لو تعذر جلب الدليل نكتفي بالنص كما هو
        }

        DateTime? dismissedAtUtc = null;
        var cookieVal = HttpContext.Request.Cookies["SlaDismissedAtUtc"];
        if (!string.IsNullOrWhiteSpace(cookieVal) &&
            DateTime.TryParse(
                cookieVal,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal,
                out var parsedDismissed))
        {
            dismissedAtUtc = parsedDismissed;
        }

        var items = rawItems
            .Select(x =>
            {
                var tsUtc = x.Timestamp.Kind == DateTimeKind.Utc
                    ? x.Timestamp
                    : DateTime.SpecifyKind(x.Timestamp, DateTimeKind.Utc);

                var isUnread = !dismissedAtUtc.HasValue || tsUtc > dismissedAtUtc.Value;
                var details = x.Details ?? string.Empty;
                var statusKey = ExtractStatusKey(details, x.Action);

                return new SlaBellItem(
                    x.Id,
                    x.CorrespondenceId,
                    x.Action,
                    FormatActionLabel(x.Action, lang),
                    statusKey,
                    FormatStatusLabel(statusKey, lang),
                    FormatDetailsForDisplay(details, deptNames, lang),
                    tsUtc,
                    isUnread);
            })
            .ToList();

        ViewBag.Lang = lang;
        ViewBag.DismissedAtUtc = dismissedAtUtc;
        ViewBag.UnreadCount = items.Count(i => i.IsUnread);

        return View(items);
    }

    private static int? TryGetCurrentEmployeeCode(HttpContext httpContext)
    {
        var claim = httpContext.User?.FindFirst("EmpCode")?.Value;
        return int.TryParse(claim, out var code) && code > 0 ? code : null;
    }

    private static string ExtractStatusKey(string details, string action)
    {
        var match = Regex.Match(details, @"Status=(?<st>[A-Za-z0-9_-]+)", RegexOptions.IgnoreCase);
        if (match.Success && !string.IsNullOrWhiteSpace(match.Groups["st"].Value))
            return match.Groups["st"].Value;

        return action switch
        {
            "TaskCompleted" => "Completed",
            "TaskCreated" or "MeetingTaskCreated" => "Open",
            "MeetingScheduled" => "Scheduled",
            _ => action
        };
    }

    private static string FormatStatusLabel(string statusKey, string lang) => (statusKey, lang) switch
    {
        ("Completed", "en") => "Completed",
        ("Completed", "fr") => "Terminé",
        ("Completed", _) => "مكتمل",

        ("Open", "en") => "Open",
        ("Open", "fr") => "Ouverte",
        ("Open", _) => "مفتوحة",

        ("Scheduled", "en") => "Scheduled",
        ("Scheduled", "fr") => "Planifiée",
        ("Scheduled", _) => "مجدول",

        ("SlaBreached", "en") => "Breached",
        ("SlaBreached", "fr") => "Dépassé",
        ("SlaBreached", _) => "متجاوز",

        ("SlaWarning", "en") => "Warning",
        ("SlaWarning", "fr") => "Alerte",
        ("SlaWarning", _) => "تنبيه",

        _ => statusKey
    };

    private static string FormatDetailsForDisplay(
        string details,
        IReadOnlyDictionary<int, string> deptNames,
        string lang)
    {
        if (string.IsNullOrWhiteSpace(details))
            return string.Empty;

        var updated = deptNames.Count == 0
            ? details
            : Regex.Replace(details, @"DeptId=(?<id>\d+)", match =>
                int.TryParse(match.Groups["id"].Value, out var id) && deptNames.TryGetValue(id, out var name)
                    ? $"Dept={name}"
                    : match.Value);

        return lang switch
        {
            "ar" => updated
                .Replace("SLA breached for", "تجاوز المهلة للمعاملة")
                .Replace("SLA approaching for", "اقتراب انتهاء المهلة للمعاملة")
                .Replace("DueUtc=", "الاستحقاق=")
                .Replace("Dept=", "الإدارة=")
                .Replace("Status=", "الحالة="),
            "fr" => updated
                .Replace("SLA breached for", "SLA dépassé pour")
                .Replace("SLA approaching for", "Échéance SLA proche pour")
                .Replace("DueUtc=", "Échéance=")
                .Replace("Dept=", "Service=")
                .Replace("Status=", "Statut="),
            _ => updated
        };
    }

    private static string ResolveActiveLang(HttpContext httpContext)
    {
        var supported = new[] { "ar", "en", "fr" };

        var queryLang = httpContext.Request.Query["lang"].ToString().ToLowerInvariant();
        if (supported.Contains(queryLang))
            return queryLang;

        var cookieLang = httpContext.Request.Cookies["AppLang"]?.ToLowerInvariant();
        if (!string.IsNullOrEmpty(cookieLang) && supported.Contains(cookieLang))
            return cookieLang;

        var cultureLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        return supported.Contains(cultureLang) ? cultureLang : "ar";
    }

    private static string FormatActionLabel(string action, string lang) => (action, lang) switch
    {
        ("SlaBreached", "en") => "SLA Breached",
        ("SlaBreached", "fr") => "SLA dépassé",
        ("SlaBreached", _) => "تجاوز المهلة (SLA)",

        ("SlaWarning", "en") => "SLA Warning",
        ("SlaWarning", "fr") => "Alerte SLA",
        ("SlaWarning", _) => "اقتراب انتهاء المهلة",

        ("MeetingScheduled", "en") => "Meeting Scheduled",
        ("MeetingScheduled", "fr") => "Réunion planifiée",
        ("MeetingScheduled", _) => "جدولة اجتماع",

        ("MeetingTaskCreated", "en") => "Meeting Task Created",
        ("MeetingTaskCreated", "fr") => "Tâche créée (réunion)",
        ("MeetingTaskCreated", _) => "مهمة من محضر اجتماع",

        ("TaskCreated", "en") => "Task Created",
        ("TaskCreated", "fr") => "Tâche créée",
        ("TaskCreated", _) => "إنشاء مهمة",

        ("TaskCompleted", "en") => "Task Completed",
        ("TaskCompleted", "fr") => "Tâche terminée",
        ("TaskCompleted", _) => "إغلاق مهمة",

        _ => action
    };
}