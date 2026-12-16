using Domain.Enums;

namespace Domain.Entities;

public class CorrespondenceAction
{
    public int Id { get; set; }
    public int CorrespondenceId { get; set; }
    public Correspondence Correspondence { get; set; } = null!;

    public int FromEmpCode { get; set; }
    public int? FromDepartmentId { get; set; }
    public int? ActingOnBehalfOfEmpCode { get; set; }

    public int? ToEmpCode { get; set; }
    public int? ToDepartmentId { get; set; }

    public RoutingActionType ActionType { get; set; }
    public string? Instructions { get; set; }
    public DateTime? DueDate { get; set; }

    public bool IsRead { get; set; }
    public DateTime? ReadAt { get; set; }
    public bool IsCompleted { get; set; }
    public DateTime? CompletedAt { get; set; }
    public string? CompletionNotes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}







