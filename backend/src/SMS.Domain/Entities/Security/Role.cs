using SMS.Domain.Common;
using SMS.Domain.Enums;

namespace SMS.Domain.Entities.Security;

public class Role : BaseEntity
{
    public UserRoleType RoleType { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public string Description { get; private set; } = string.Empty;

    public ICollection<UserRole> UserRoles { get; private set; } = new List<UserRole>();

    private Role() { }

    public Role(UserRoleType roleType, string description)
    {
        RoleType = roleType;
        Name = roleType.ToString();
        Description = description;
    }
}

public class UserRole
{
    public Guid UserId { get; private set; }
    public User User { get; private set; } = null!;

    public Guid RoleId { get; private set; }
    public Role Role { get; private set; } = null!;

    public DateTime AssignedAtUtc { get; private set; } = DateTime.UtcNow;

    private UserRole() { }

    public UserRole(Guid userId, Guid roleId)
    {
        UserId = userId;
        RoleId = roleId;
        AssignedAtUtc = DateTime.UtcNow;
    }
}
