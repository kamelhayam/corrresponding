using System.Net;
using System.Net.Mail;
using Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Infrastructure.Services;

public interface ISlaNotificationService
{
    Task NotifySlaAsync(
        CorrespondenceAuditLog auditLog,
        int? departmentId,
        CancellationToken ct = default);
}

public sealed class SlaNotificationOptions
{
    public bool EnableEmail { get; init; } = false;
    public string SmtpHost { get; init; } = string.Empty;
    public int SmtpPort { get; init; } = 587;
    public bool UseSsl { get; init; } = true;
    public string? Username { get; init; }
    public string? Password { get; init; }
    public string FromAddress { get; init; } = "hkamel@arado.org";
    public string FromName { get; init; } = "Correspondence SLA Monitor";
    public string? FallbackRecipientEmail { get; init; }
}

public sealed class SlaNotificationService(
    ILogger<SlaNotificationService> logger,
    IOptions<SlaNotificationOptions> options) : ISlaNotificationService
{
    private readonly SlaNotificationOptions _options = options.Value;

    public async Task NotifySlaAsync(
        CorrespondenceAuditLog auditLog,
        int? departmentId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(auditLog);
        ct.ThrowIfCancellationRequested();

        var action = auditLog.Action ?? string.Empty;
        var details = auditLog.Details ?? string.Empty;
        var isBreached = string.Equals(action, "SlaBreached", StringComparison.OrdinalIgnoreCase);

        using var scope = logger.BeginScope(new Dictionary<string, object?>
        {
            ["CorrespondenceId"] = auditLog.CorrespondenceId,
            ["EmpCode"] = auditLog.EmpCode,
            ["DepartmentId"] = departmentId,
            ["SlaAction"] = action
        });

        if (isBreached)
        {
            logger.LogWarning(
                "SLA BREACHED | CorrId={CorrId} | EmpCode={EmpCode} | DeptId={DeptId} | Details={Details}",
                auditLog.CorrespondenceId,
                auditLog.EmpCode,
                departmentId,
                details);
        }
        else
        {
            logger.LogInformation(
                "SLA WARNING | CorrId={CorrId} | EmpCode={EmpCode} | DeptId={DeptId} | Action={Action} | Details={Details}",
                auditLog.CorrespondenceId,
                auditLog.EmpCode,
                departmentId,
                action,
                details);
        }

        if (_options.EnableEmail &&
            !string.IsNullOrWhiteSpace(_options.SmtpHost) &&
            !string.IsNullOrWhiteSpace(_options.FallbackRecipientEmail))
        {
            await TrySendEmailAsync(
                toEmail: _options.FallbackRecipientEmail.Trim(),
                subject: isBreached
                    ? $"[SLA Breached] Correspondence #{auditLog.CorrespondenceId}"
                    : $"[SLA Warning] Correspondence #{auditLog.CorrespondenceId}",
                body: $"Action: {action}\nCorrespondenceId: {auditLog.CorrespondenceId}\nEmpCode: {auditLog.EmpCode}\nDepartmentId: {departmentId?.ToString() ?? "N/A"}\nDetails: {details}",
                ct);
        }
    }

    private async Task TrySendEmailAsync(
        string toEmail,
        string subject,
        string body,
        CancellationToken ct)
    {
        try
        {
            using var message = new MailMessage
            {
                From = new MailAddress(_options.FromAddress, _options.FromName),
                Subject = subject,
                Body = body,
                IsBodyHtml = false
            };
            message.To.Add(toEmail);

            using var client = new SmtpClient(_options.SmtpHost, _options.SmtpPort)
            {
                EnableSsl = _options.UseSsl
            };

            if (!string.IsNullOrWhiteSpace(_options.Username))
            {
                client.Credentials = new NetworkCredential(_options.Username, _options.Password);
            }

            ct.ThrowIfCancellationRequested();
            await client.SendMailAsync(message, ct);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to send SLA notification email to {Recipient}.", toEmail);
        }
    }
}