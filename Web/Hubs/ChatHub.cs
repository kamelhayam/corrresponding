using Domain.Entities;
using Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace Web.Hubs;

[Authorize]
public class ChatHub(CorrespondenceDbContext db) : Hub
{
    public async Task JoinCorrespondenceRoom(long correspondenceId)
    {
        await Groups.AddToGroupAsync(Context.ConnectionId, $"corr-{correspondenceId}");
    }

    public async Task SendDirectMessage(int receiverEmpCode, string body, long? correspondenceId = null)
    {
        var text = body?.Trim();
        if (string.IsNullOrWhiteSpace(text) || receiverEmpCode <= 0)
            return;

        var senderCode = GetCurrentEmployeeCode();
        var msg = new ChatMessage
        {
            SenderEmpCode = senderCode,
            ReceiverEmpCode = receiverEmpCode,
            CorrespondenceId = correspondenceId is > 0 ? correspondenceId : null,
            Body = text,
            SentAtUtc = DateTime.UtcNow
        };

        db.ChatMessages.Add(msg);
        await db.SaveChangesAsync();

        if (msg.CorrespondenceId.HasValue)
        {
            db.CorrespondenceAuditLogs.Add(new CorrespondenceAuditLog
            {
                CorrespondenceId = (int)msg.CorrespondenceId.Value,
                EmpCode = receiverEmpCode,
                Action = "ChatMessageReceived",
                Details = $"New chat message from EmpCode {senderCode}. Status=Unread",
                IpAddress = Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString(),
                Timestamp = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var payload = new
        {
            msg.Id,
            msg.SenderEmpCode,
            msg.ReceiverEmpCode,
            msg.CorrespondenceId,
            msg.Body,
            SentAtUtc = msg.SentAtUtc.ToString("yyyy-MM-dd HH:mm")
        };

        await Clients.User(receiverEmpCode.ToString()).SendAsync("ReceiveMessage", payload);
        await Clients.Caller.SendAsync("ReceiveMessage", payload);
    }

    private int GetCurrentEmployeeCode()
    {
        var val = Context.User?.FindFirst("EmpCode")?.Value;
        return int.TryParse(val, out var code) && code > 0
            ? code
            : throw new HubException("EmpCode claim is missing.");
    }
}