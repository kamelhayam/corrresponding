using Domain.Enums;

namespace Domain.Entities;

public class CorrespondenceTask
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }

    // ربط اختياري بمعاملة أو محضر اجتماع
    public int? CorrespondenceId { get; set; }
    public Correspondence? Correspondence { get; set; }
    public int? MeetingId { get; set; }

    public int AssignedToEmpCode { get; set; }
    public int? AssignedToDepartmentId { get; set; }
    public int CreatedByEmpCode { get; set; }

    public PriorityLevel Priority { get; set; } = PriorityLevel.Normal;
    public string Status { get; set; } = "Open"; // Open, InProgress, Completed, Cancelled
    public DateTime? DueDate { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? CompletedAtUtc { get; set; }
    public string? CompletionNotes { get; set; }
    public Meeting? Meeting { get; set; }
}