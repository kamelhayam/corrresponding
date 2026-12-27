namespace Domain.Entities;

public class Meeting
{
    public int Id { get; set; }
    public string MeetingCode { get; set; } = string.Empty; // مثال: MTG-2026-0001
    public string Title { get; set; } = string.Empty;
    public string? Agenda { get; set; }
    public string? LocationOrLink { get; set; }

    public DateTime StartAtUtc { get; set; }
    public DateTime? EndAtUtc { get; set; }

    public int OrganizerEmpCode { get; set; }
    public int? DepartmentId { get; set; }
    public int? CorrespondenceId { get; set; }
    public Correspondence? Correspondence { get; set; }

    public string Status { get; set; } = "Scheduled"; // Scheduled, InProgress, Completed, Cancelled
    public string? MinutesSummary { get; set; }
    public string? Decisions { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public ICollection<MeetingAttendee> Attendees { get; set; } = [];
    public ICollection<CorrespondenceTask> ActionTasks { get; set; } = [];
}

public class MeetingAttendee
{
    public int Id { get; set; }
    public int MeetingId { get; set; }
    public Meeting? Meeting { get; set; }

    public int EmpCode { get; set; }
    public int? DepartmentId { get; set; }
    public string Role { get; set; } = "Attendee"; // Chair, Attendee, Rapporteur
    public string AttendanceStatus { get; set; } = "Invited"; // Invited, Accepted, Declined, Attended
}