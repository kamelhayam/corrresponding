using System.Globalization;
using System.Text.RegularExpressions;

namespace Web.Helpers;

public static class AuditFormattingHelper
{
    private static readonly Regex DeptIdRegex = new(
        @"DeptId=(?<id>\d+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static string ResolveActiveLang(HttpContext? httpContext)
    {
        if (httpContext is not null)
        {
            var queryLang = httpContext.Request.Query["lang"].ToString().ToLowerInvariant();
            if (queryLang is "ar" or "en" or "fr")
                return queryLang;

            var cookieLang = httpContext.Request.Cookies["AppLang"]?.ToLowerInvariant();
            if (cookieLang is "ar" or "en" or "fr")
                return cookieLang;
        }

        var cultureLang = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        return cultureLang is "ar" or "en" or "fr" ? cultureLang : "ar";
    }

    public static string FormatActionLabel(string? action, string lang) => (action, lang) switch
    {
        ("SlaBreached", "en") => "SLA Breached",
        ("SlaBreached", "fr") => "SLA dépassé",
        ("SlaBreached", _) => "تجاوز المهلة (SLA)",

        ("SlaWarning", "en") => "SLA Warning",
        ("SlaWarning", "fr") => "Alerte SLA",
        ("SlaWarning", _) => "اقتراب انتهاء المهلة",

        _ => action ?? string.Empty
    };

    public static string FormatDetailsForDisplay(
        string? details,
        IReadOnlyDictionary<int, string> deptNames,
        string lang)
    {
        if (string.IsNullOrWhiteSpace(details))
            return string.Empty;

        var updated = deptNames.Count == 0
            ? details
            : DeptIdRegex.Replace(details, match =>
                int.TryParse(match.Groups["id"].Value, out var id) && deptNames.TryGetValue(id, out var name)
                    ? $"Dept={name}"
                    : match.Value);

        return lang switch
        {
            "ar" => updated
                .Replace("SLA breached for", "تجاوز المهلة للمعاملة")
                .Replace("SLA approaching for", "اقتراب انتهاء المهلة للمعاملة")
                .Replace("DueUtc=", "الاستحقاق=")
                .Replace("Dept=", "الإدارة="),
            "fr" => updated
                .Replace("SLA breached for", "SLA dépassé pour")
                .Replace("SLA approaching for", "Échéance SLA proche pour")
                .Replace("DueUtc=", "Échéance=")
                .Replace("Dept=", "Service="),
            _ => updated
        };
    }
}