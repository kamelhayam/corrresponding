using Domain.Entities;
using Domain.Enums;

namespace Infrastructure.Services;

public sealed record AiAnalysisResult(
    string SummaryAr,
    SecurityClassification SuggestedClassification,
    PriorityLevel SuggestedPriority,
    string SuggestedDepartmentHint,
    int? SuggestedDepartmentId,
    int ConfidencePercent,
    IReadOnlyList<string> Keywords,
    IReadOnlyList<string> RiskFlags,
    IReadOnlyList<string> ActionItems,
    string DraftReplyAr,
    string Provider);

public interface ICorrespondenceAiService
{
    Task<AiAnalysisResult> AnalyzeAsync(Correspondence correspondence, CancellationToken ct = default);
}

public sealed class RuleBasedCorrespondenceAiService(
    IOrganizationDirectoryService? directoryService = null) : ICorrespondenceAiService
{
    private static readonly string[] UrgentTerms = ["عاجل", "فوري", "urgent", "مهم جداً", "مستعجل"];
    private static readonly string[] TopUrgentTerms = ["سري للغاية", "top secret", "رئاسي", "دبلوماسي", "فوري جداً"];
    private static readonly string[] ConfidentialTerms = ["سري", "confidential", "اعتماد دبلوماسي"];

    private static readonly (string[] Keywords, string Hint, string MatchToken)[] DepartmentRules =
    [
        (["تدريب", "ملتقى", "برنامج", "أكاديمية", "ورشة"], "التدريب وبناء القدرات", "تدريب"),
        (["مالي", "ميزانية", "سداد", "مستحقات", "فاتورة"], "الشؤون المالية والإدارية", "مالي"),
        (["قانون", "اتفاقية", "عقد", "لائحة", "فتوى"], "الشؤون القانونية", "قانون"),
        (["تقني", "رقمي", "نظام", "بيانات", "أمن", "بوابة"], "تقنية المعلومات والتحول الرقمي", "معلومات"),
        (["مراسم", "سفر", "تأشيرة", "استقبال"], "المراسم والعلاقات العامة", "مراسم")
    ];

    private static readonly string[] KeywordDictionary =
    [
        "تعاون", "تدريب", "تحول رقمي", "مراسم", "سفر", "اعتماد",
        "اتفاقية", "ميزانية", "ملتقى", "تقارير", "متابعة", "عاجل"
    ];

    public async Task<AiAnalysisResult> AnalyzeAsync(Correspondence correspondence, CancellationToken ct = default)
    {
        var text = string.Join(" ", new[]
        {
            correspondence.SubjectAr,
            correspondence.SubjectEn,
            correspondence.SubjectFr,
            correspondence.ReferenceNumber,
            correspondence.ExternalReferenceNumber
        }.Where(s => !string.IsNullOrWhiteSpace(s))).Trim();

        // 1. الأولوية المقترحة (مع احترام أولوية المعاملة الحالية كحد أدنى)
        var priority = correspondence.Priority;
        if (ContainsAny(text, UrgentTerms) && priority < PriorityLevel.Urgent)
            priority = PriorityLevel.Urgent;

        if (ContainsAny(text, TopUrgentTerms))
            priority = PriorityLevel.TopUrgent;

        // 2. التصنيف الأمني المقترح
        var classification = correspondence.Classification;
        if (ContainsAny(text, TopUrgentTerms))
            classification = SecurityClassification.TopSecret;
        else if (ContainsAny(text, ConfidentialTerms) && classification < SecurityClassification.Confidential)
            classification = SecurityClassification.Confidential;

        // 3. الإدارة المقترحة (ربط اختياري بـ IOrganizationDirectoryService)
        var deptHint = "الأمانة العامة / المتابعة";
        int? deptId = null;

        var matchedRule = DepartmentRules.FirstOrDefault(r => ContainsAny(text, r.Keywords));
        if (matchedRule.Keywords is not null)
        {
            deptHint = matchedRule.Hint;
            if (directoryService is not null)
            {
                var departments = await directoryService.GetActiveDepartmentsAsync(ct);
                var deptMatch = departments.FirstOrDefault(d =>
                    d.DeptName.Contains(matchedRule.MatchToken, StringComparison.OrdinalIgnoreCase));
                if (deptMatch is not null)
                {
                    deptHint = deptMatch.DeptName;
                    deptId = deptMatch.DeptId;
                }
            }
        }

        // 4. الكلمات المفتاحية والمخاطر
        var keywords = KeywordDictionary
            .Where(k => text.Contains(k, StringComparison.OrdinalIgnoreCase))
            .Take(6)
            .ToList();

        var risks = new List<string>();
        var nowUtc = DateTime.UtcNow;

        if (correspondence.DueDate.HasValue && correspondence.DueDate.Value < nowUtc)
            risks.Add($"متجاوزة لموعد الاستحقاق ({correspondence.DueDate.Value.ToLocalTime():yyyy-MM-dd}).");
        else if (correspondence.DueDate.HasValue && (correspondence.DueDate.Value - nowUtc).TotalDays <= 2)
            risks.Add("موعد الاستحقاق خلال أقل من 48 ساعة.");

        if (classification is SecurityClassification.Confidential or SecurityClassification.TopSecret)
            risks.Add("تتطلب التزاماً صارماً بضوابط السرية ومنع التداول غير المصرح.");

        if (correspondence.Direction == CorrespondenceDirection.Incoming && correspondence.ExternalOrganizationId is null)
            risks.Add("معاملة واردة غير مرتبطة بجهة خارجية.");

        // 5. الملخص والبنود ومسودة الرد
        var orgName = correspondence.ExternalOrganization?.NameAr ?? "داخلي";
        var subjectDisplay = string.IsNullOrWhiteSpace(text) ? "بدون موضوع نصي" : text;

        var summary = string.IsNullOrWhiteSpace(correspondence.SubjectAr)
            ? $"معاملة رقم {correspondence.ReferenceNumber} ({correspondence.Direction}) — الجهة: {orgName}."
            : $"ملخص ({correspondence.ReferenceNumber}): {correspondence.SubjectAr.Trim()} — الجهة: {orgName} — الحالة: {correspondence.Status}.";

        var actions = new List<string>
        {
            "مراجعة المرفقات والتحقق من اكتمال البيانات.",
            $"إحالة إلى: {deptHint}."
        };

        if (correspondence.DueDate.HasValue)
            actions.Add($"الالتزام بموعد الاستحقاق: {correspondence.DueDate.Value.ToLocalTime():yyyy-MM-dd}.");

        var refForReply = string.IsNullOrWhiteSpace(correspondence.ExternalReferenceNumber)
            ? correspondence.ReferenceNumber
            : correspondence.ExternalReferenceNumber;

        //var draftReplyAr = correspondence.Direction == CorrespondenceDirection.Incoming
        //    ? $"إشارة إلى خطابكم رقم ({refForReply}) بشأن «{subjectDisplay}»، نحيطكم علماً باستلام المعاملة وجارٍ إحالتها إلى {deptHint} للدراسة وإفادة الرأي."
        //    : $"تم إعداد متابعة المعاملة ({correspondence.ReferenceNumber}) وتوجيهها إلى {deptHint} لاستكمال الإجراءات.";



        var draftReplyAr = correspondence.Direction == CorrespondenceDirection.Incoming
    ? $"إشارة إلى خطابكم رقم ({refForReply}) بشأن «{subjectDisplay}»، نحيطكم علماً باستلام المعاملة وجارٍ إحالتها إلى {deptHint} للدراسة وإفادة الرأي."
    : $"نرفق لسيادتكم المعاملة رقم ({correspondence.ReferenceNumber}) بشأن «{subjectDisplay}» والموجّهة إلى {deptHint} للاطلاع واتخاذ اللازم.";

        var confidence = Math.Clamp(65 + (keywords.Count * 4) + (deptId.HasValue ? 8 : 0) - (risks.Count * 4), 50, 95);

        return new AiAnalysisResult(
            SummaryAr: summary,
            SuggestedClassification: classification,
            SuggestedPriority: priority,
            SuggestedDepartmentHint: deptHint,
            SuggestedDepartmentId: deptId,
            ConfidencePercent: confidence,
            Keywords: keywords,
            RiskFlags: risks,
            ActionItems: actions,
            DraftReplyAr: draftReplyAr,
            Provider: "RuleBased-v1.1");
    }

    private static bool ContainsAny(string text, IEnumerable<string> terms) =>
        !string.IsNullOrWhiteSpace(text) &&
        terms.Any(t => text.Contains(t, StringComparison.OrdinalIgnoreCase));
}