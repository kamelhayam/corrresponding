namespace Domain.Entities;

public class ChatMessage
{
    public long Id { get; set; }
    public int SenderEmpCode { get; set; }
    public int? ReceiverEmpCode { get; set; } // null لو غرفة/معاملة عامة
    public long? CorrespondenceId { get; set; }
    public string Body { get; set; } = string.Empty;
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime? ReadAtUtc { get; set; }
}