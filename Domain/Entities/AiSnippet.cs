namespace Domain.Entities;

public class AiSnippet
{
    public int Id { get; set; }
    public int OwnerEmpCode { get; set; }
    public int? DepartmentId { get; set; }
    public string TitleAr { get; set; } = string.Empty;
    public string Category { get; set; } = "Reply";
    public string Language { get; set; } = "ar";
    public string Body { get; set; } = string.Empty;
    public bool IsSharedWithDept { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}