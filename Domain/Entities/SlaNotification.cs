namespace Domain.Entities;

public sealed class SlaNotification
{
    public long Id { get; set; }
    public int CorrespondenceId { get; set; }
    public int? RecipientEmpCode { get; set; }
    public string? RecipientEmail { get; set; }
    public int? DepartmentId { get; set; }
    public string Action { get; set; } = string.Empty; // SlaWarning | SlaBreached
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime? ReadAtUtc { get; set; }
    public bool EmailSent { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}