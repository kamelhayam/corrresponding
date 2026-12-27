namespace Domain.Entities;

public class CorrespondenceAiInsight
{
    public int Id { get; set; }
    public int CorrespondenceId { get; set; }
    public Correspondence? Correspondence { get; set; }

    public string SummaryAr { get; set; } = string.Empty;
    public string SuggestedClassification { get; set; } = "Restricted";
    public string SuggestedPriority { get; set; } = "Normal";
    public string SuggestedDepartmentHint { get; set; } = string.Empty;
    public string? ExtractedActionItems { get; set; }
    public string Provider { get; set; } = "RuleBased-v1";

    public int RequestedByEmpCode { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public string? KeywordsJson { get; set; }
    public string? RiskFlagsJson { get; set; }
    public string? DraftReplyAr { get; set; }

    public string ExecutiveBriefAr { get; set; } = string.Empty;
    public int? SuggestedDepartmentId { get; set; }
    public int ConfidencePercent { get; set; } = 75;
}