using Domain.Enums;

namespace Domain.Entities;

public enum RetentionActionType
{
    FlagForReview = 0,
    MoveToArchive = 1,
    MarkColdStorage = 2
}

public class RetentionPolicy
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public CorrespondenceDirection? Direction { get; set; }
    public SecurityClassification? Classification { get; set; }
    public int RetentionDays { get; set; } = 365;
    public RetentionActionType ActionType { get; set; } = RetentionActionType.MoveToArchive;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}