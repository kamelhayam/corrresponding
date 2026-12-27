using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Web.Data;
using  Domain.Entities;
namespace Web.Security;

public static class CorrespondenceFunctions
{
    public const string Index = "Correspondence.Index";
    public const string MyInbox = "Correspondence.MyInbox";
    public const string Details = "Correspondence.Details";
    public const string CreateIncoming = "Correspondence.CreateIncoming";
    public const string CreateOutgoingDraft = "Correspondence.CreateOutgoingDraft";
    public const string CreateInternalMemo = "Correspondence.CreateInternalMemo";
    public const string RouteAction = "Correspondence.RouteAction";
    public const string SubmitForApproval = "Correspondence.SubmitForApproval";
    public const string ApproveAndDispatch = "Correspondence.ApproveAndDispatch";
    public const string Reject = "Correspondence.Reject";
    public const string ScanLookup = "Correspondence.ScanLookup";
    public const string ConfirmReceipt = "Correspondence.ConfirmReceipt";
    public const string CloseCorrespondence = "Correspondence.CloseCorrespondence";
    public const string UploadAttachments = "Correspondence.UploadAttachments";
    public const string DownloadAttachment = "Correspondence.DownloadAttachment";
    public const string PreviewAttachment = "Correspondence.PreviewAttachment";
    public const string SaveSignature = "Correspondence.SaveSignature";
    public const string SaveSignedDocument = "Correspondence.SaveSignedDocument";


    public const string OrganizationsIndex = "Organizations.Index";
    public const string OrganizationsManage = "Organizations.Manage";
    public const string TasksIndex = "Tasks.Index";
    public const string TasksManage = "Tasks.Manage";
    public const string MeetingsIndex = "Meetings.Index";
    public const string MeetingsManage = "Meetings.Manage";
    public const string ReportsIndex = "Reports.Index";
    public const string ReportsExport = "Reports.Export";
    public const string AiAnalyze = "AI.Analyze";

    public const string AiSnippetsManage = "AI.Snippets";
    public const string AuditIndex = "Audit.Index";
    public const string AuditExport = "Audit.Export";


    public static readonly IReadOnlyList<(string Key, string TitleAr, string RoleName)> All =
    [
        (Index, "عرض سجل المراسلات", "Fn.Correspondence.Index"),
        (MyInbox, "عرض صندوق الوارد الخاص بي", "Fn.Correspondence.MyInbox"),
        (Details, "عرض تفاصيل المعاملة", "Fn.Correspondence.Details"),
        (CreateIncoming, "قيد وارد خارجي", "Fn.Correspondence.CreateIncoming"),
        (CreateOutgoingDraft, "إنشاء مسودة صادر خارجي", "Fn.Correspondence.CreateOutgoingDraft"),
        (CreateInternalMemo, "إرسال مذكرة / تعميم داخلي", "Fn.Correspondence.CreateInternalMemo"),
        (RouteAction, "إحالة معاملة", "Fn.Correspondence.RouteAction"),
        (SubmitForApproval, "رفع للاعتماد النهائي", "Fn.Correspondence.SubmitForApproval"),
        (ApproveAndDispatch, "اعتماد وتصدير المعاملة", "Fn.Correspondence.ApproveAndDispatch"),
        (Reject, "رفض وإعادة المعاملة", "Fn.Correspondence.Reject"),
        (ScanLookup, "بحث/مسح باركود أو QR", "Fn.Correspondence.ScanLookup"),
        (ConfirmReceipt, "تأكيد الاستلام بالمسح", "Fn.Correspondence.ConfirmReceipt"),
        (CloseCorrespondence, "إغلاق المعاملة", "Fn.Correspondence.CloseCorrespondence"),
        (UploadAttachments, "رفع مرفقات", "Fn.Correspondence.UploadAttachments"),
        (DownloadAttachment, "تحميل مرفق", "Fn.Correspondence.DownloadAttachment"),
        (PreviewAttachment, "معاينة مرفق", "Fn.Correspondence.PreviewAttachment"),
        (SaveSignature, "حفظ التوقيع الإلكتروني", "Fn.Correspondence.SaveSignature"),
        (SaveSignedDocument, "حفظ المستند الموقّع", "Fn.Correspondence.SaveSignedDocument"),
        (OrganizationsIndex, "عرض دليل الجهات الخارجية", "Fn.Organizations.Index"),
 
        (OrganizationsManage, "إضافة وتفعيل/تعطيل الجهات الخارجية", "Fn.Organizations.Manage"),
        (TasksIndex, "عرض المهام والمتابعة", "Fn.Tasks.Index"),
(TasksManage, "إنشاء وتحديث وإغلاق المهام", "Fn.Tasks.Manage"),
        (MeetingsIndex, "عرض الاجتماعات والمحاضر", "Fn.Meetings.Index"),
(MeetingsManage, "إنشاء وإدارة الاجتماعات وتوليد المهام", "Fn.Meetings.Manage"),
        (ReportsIndex, "عرض لوحة المؤشرات والتقارير", "Fn.Reports.Index"),
(ReportsExport, "تصدير التقارير الإحصائية", "Fn.Reports.Export"),
        (AiAnalyze, "تلخيص وتصنيف المعاملات بالذكاء الاصطناعي", "Fn.AI.Analyze"),
   (AiSnippetsManage, "إدارة مكتبة القصاصات بالذكاء الاصطناعي", "Fn.AI.Snippets"),
(AuditIndex, "عرض سجل التدقيق والرقابة", "Fn.Audit.Index"),
(AuditExport, "تصدير تقارير التدقيق (CSV)", "Fn.Audit.Export")
    ];

    public static string ToRoleName(string functionKey) =>
        All.FirstOrDefault(x => x.Key == functionKey).RoleName ?? $"Fn.{functionKey}";
}


[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = true)]
public sealed class RequireFunctionAttribute : TypeFilterAttribute
{
    public RequireFunctionAttribute(string functionKey) : base(typeof(RequireFunctionFilter))
    {
        Arguments = [functionKey];
    }
}

public sealed class RequireFunctionFilter(
    string functionKey,
    CorrespondenceDbContext db) : IAsyncAuthorizationFilter
{
    public async Task OnAuthorizationAsync(AuthorizationFilterContext context)
    {
        var user = context.HttpContext.User;
        if (user.Identity?.IsAuthenticated != true)
        {
            context.Result = new ChallengeResult();
            return;
        }

        if (user.IsInRole(AppRoles.Admin))
            return;

        var roleName = CorrespondenceFunctions.ToRoleName(functionKey);
        if (user.IsInRole(roleName))
            return;

        var empClaim = user.FindFirst("EmpCode")?.Value;
        if (!int.TryParse(empClaim, out var empCode))
        {
            context.Result = new ForbidResult();
            return;
        }

        var allowed = await db.Set<UserFunctionPermission>()
            .AsNoTracking()
            .AnyAsync(
                p => p.EmpCode == empCode && p.FunctionKey == functionKey,
                context.HttpContext.RequestAborted);

        if (!allowed)
            context.Result = new ForbidResult();
    }
}