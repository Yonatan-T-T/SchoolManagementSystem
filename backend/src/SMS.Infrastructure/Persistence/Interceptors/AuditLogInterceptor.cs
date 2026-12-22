using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SMS.Domain.Entities.Coursework;
using SMS.Domain.Entities.Faculty;
using SMS.Domain.Entities.Finance;
using SMS.Domain.Entities.Security;
using SMS.Domain.Entities.Students;
using SMS.Application.Common.Interfaces;

namespace SMS.Infrastructure.Persistence.Interceptors;

public class AuditLogInterceptor : SaveChangesInterceptor
{
    private readonly ICurrentUserService _currentUserService;

    private static readonly HashSet<Type> SensitiveEntities = new()
    {
        typeof(GradeRecord),
        typeof(GradeChangeRequest),
        typeof(StudentPayment),
        typeof(StudentInvoice),
        typeof(FinancialHold),
        typeof(FeeWaiverRequest),
        typeof(Enrollment),
        typeof(User),
        typeof(FacultyLeaveRequest)
    };

    /// <summary>Never written to the audit log.</summary>
    internal static readonly HashSet<string> OmittedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(User.PasswordHash),
        nameof(User.MfaSecret),
        nameof(User.MfaLastUsedStep),
        nameof(User.RowVersion),
        "TokenHash"
    };

    /// <summary>Written as "***": the change is recorded, the value is not.</summary>
    internal static readonly HashSet<string> MaskedProperties = new(StringComparer.OrdinalIgnoreCase)
    {
        nameof(User.NationalId)
    };

    public AuditLogInterceptor(ICurrentUserService currentUserService)
    {
        _currentUserService = currentUserService;
    }

    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        var context = eventData.Context;
        if (context == null)
            return await base.SavingChangesAsync(eventData, result, cancellationToken);

        var auditEntries = new List<AuditLog>();

        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.Entity is AuditLog || entry.State is EntityState.Detached or EntityState.Unchanged)
                continue;

            var entityType = entry.Entity.GetType();
            if (!SensitiveEntities.Contains(entityType))
                continue;

            string action = entry.State switch
            {
                EntityState.Added => "INSERT",
                EntityState.Modified => "UPDATE",
                EntityState.Deleted => "DELETE",
                _ => entry.State.ToString()
            };

            var oldValues = new Dictionary<string, object?>();
            var newValues = new Dictionary<string, object?>();
            var changedColumns = new List<string>();

            string entityId = "N/A";
            var primaryKey = entry.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey());
            if (primaryKey != null && primaryKey.CurrentValue != null)
            {
                entityId = primaryKey.CurrentValue.ToString() ?? "N/A";
            }

            foreach (var property in entry.Properties)
            {
                string propertyName = property.Metadata.Name;

                // Secrets never enter the audit trail, not even as a hash.
                if (OmittedProperties.Contains(propertyName))
                {
                    continue;
                }

                // Personal identifiers: the audit records that they changed, never their value.
                bool masked = MaskedProperties.Contains(propertyName);
                object? Show(object? v) => masked && v != null ? "***" : v;

                switch (entry.State)
                {
                    case EntityState.Added:
                        newValues[propertyName] = Show(property.CurrentValue);
                        break;

                    case EntityState.Deleted:
                        oldValues[propertyName] = Show(property.OriginalValue);
                        break;

                    case EntityState.Modified:
                        if (property.IsModified)
                        {
                            changedColumns.Add(propertyName);
                            oldValues[propertyName] = Show(property.OriginalValue);
                            newValues[propertyName] = Show(property.CurrentValue);
                        }
                        break;
                }
            }

            var auditLog = new AuditLog(
                userId: _currentUserService.UserId,
                userEmail: _currentUserService.Email,
                role: _currentUserService.Role,
                action: action,
                entityName: entityType.Name,
                entityId: entityId,
                oldValues: oldValues.Count > 0 ? JsonSerializer.Serialize(oldValues) : null,
                newValues: newValues.Count > 0 ? JsonSerializer.Serialize(newValues) : null,
                affectedColumns: changedColumns.Count > 0 ? string.Join(",", changedColumns) : null,
                ipAddress: _currentUserService.IpAddress,
                userAgent: _currentUserService.UserAgent);

            auditEntries.Add(auditLog);
        }

        if (auditEntries.Count > 0)
        {
            context.Set<AuditLog>().AddRange(auditEntries);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }
}
