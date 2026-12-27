using Domain.Enums;

namespace Web.Helpers;

public static class CorrespondenceUiHelper
{
    public static (string CssClass, string LabelAr) GetStatusBadge(CorrespondenceStatus status)
    {
        return status.ToString() switch
        {
            "Registered" => ("status-registered", "مقيدة"),
            "PendingApproval" => ("status-pending-approval", "بانتظار الاعتماد"),
            "InProgress" => ("status-in-progress", "قيد التنفيذ"),
            "UnderReview" => ("status-under-review", "قيد المراجعة"),
            "Dispatched" => ("status-dispatched", "معتمدة / صادرة"),
            "Closed" => ("status-closed", "مغلقة"),
            "Rejected" => ("status-rejected", "مرفوضة"),
            "Draft" => ("status-closed", "مسودة"),
            _ => ("status-closed", status.ToString())
        };
    }
}