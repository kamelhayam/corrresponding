using Domain.Enums;

namespace Web.Models;

public sealed record DepartmentWorkloadRow(
    int DepartmentId,
    string DepartmentName,
    int CorrespondencesCount,
    int OpenTasksCount,
    int MeetingsCount);

public sealed record OverdueItemRow(
    string Kind,
    int Id,
    string Code,
    string Title,
    string AssigneeLabel,
    DateTime DueDateUtc);

public sealed class ReportsDashboardViewModel
{
    public DateTime FromDate { get; set; }
    public DateTime ToDate { get; set; }

    public int TotalCorrespondences { get; set; }
    public int IncomingCount { get; set; }
    public int OutgoingCount { get; set; }
    public int InternalCount { get; set; }
    public int PendingApprovalCount { get; set; }
    public int OverdueCorrespondencesCount { get; set; }

    public int TotalTasks { get; set; }
    public int OpenTasksCount { get; set; }
    public int CompletedTasksCount { get; set; }
    public int OverdueTasksCount { get; set; }

    public int TotalMeetings { get; set; }
    public int ScheduledMeetingsCount { get; set; }
    public int CompletedMeetingsCount { get; set; }

    public Dictionary<CorrespondenceStatus, int> ByStatus { get; set; } = [];
    public List<DepartmentWorkloadRow> DepartmentWorkload { get; set; } = [];
    public List<OverdueItemRow> OverdueItems { get; set; } = [];
}