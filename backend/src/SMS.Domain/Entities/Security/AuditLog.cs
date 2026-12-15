namespace SMS.Domain.Entities.Security;

public class AuditLog
{
    public long Id { get; private set; }
    public Guid? UserId { get; private set; }
    public string? UserEmail { get; private set; }
    public string? Role { get; private set; }
    public string Action { get; private set; } = string.Empty;
    public string EntityName { get; private set; } = string.Empty;
    public string EntityId { get; private set; } = string.Empty;
    public DateTime TimestampUtc { get; private set; } = DateTime.UtcNow;
    public string? IpAddress { get; private set; }
    public string? UserAgent { get; private set; }
    public string? OldValues { get; private set; }
    public string? NewValues { get; private set; }
    public string? AffectedColumns { get; private set; }

    private AuditLog() { }

    public AuditLog(
        Guid? userId,
        string? userEmail,
        string? role,
        string action,
        string entityName,
        string entityId,
        string? oldValues,
        string? newValues,
        string? affectedColumns,
        string? ipAddress = null,
        string? userAgent = null)
    {
        UserId = userId;
        UserEmail = userEmail;
        Role = role;
        Action = action;
        EntityName = entityName;
        EntityId = entityId;
        OldValues = oldValues;
        NewValues = newValues;
        AffectedColumns = affectedColumns;
        IpAddress = ipAddress;
        UserAgent = userAgent;
        TimestampUtc = DateTime.UtcNow;
    }
}
