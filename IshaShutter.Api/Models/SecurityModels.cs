using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IshaShutter.Api.Models;

[Table("Roles")]
public class Role : BaseEntity
{
    [Key]
    public int RoleId { get; set; }

    [Required, MaxLength(50)]
    public string RoleName { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Description { get; set; }

    public bool IsActive { get; set; } = true;

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
    public ICollection<RolePrivilege> RolePrivileges { get; set; } = new List<RolePrivilege>();
}

[Table("Users")]
public class User : BaseEntity
{
    [Key]
    public int UserId { get; set; }

    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, MaxLength(50)]
    public string UserName { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? Email { get; set; }

    [MaxLength(15)]
    public string? Mobile { get; set; }

    [Required, MaxLength(255)]
    public string PasswordHash { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;
    public DateTime? LastLoginAt { get; set; }

    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
    public ICollection<UserRefreshToken> RefreshTokens { get; set; } = new List<UserRefreshToken>();
}

[Table("UserRoles")]
public class UserRole : BaseEntity
{
    [Key]
    public int UserRoleId { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
}

[Table("Menus")]
public class Menu : BaseEntity
{
    [Key]
    public int MenuId { get; set; }

    [Required, MaxLength(50)]
    public string MenuCode { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string MenuName { get; set; } = string.Empty;

    public int? ParentId { get; set; }
    public Menu? Parent { get; set; }

    [MaxLength(100)]
    public string? RoutePath { get; set; }

    [MaxLength(50)]
    public string? IconName { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<Menu> Children { get; set; } = new List<Menu>();
    public ICollection<RolePrivilege> RolePrivileges { get; set; } = new List<RolePrivilege>();
}

[Table("RolePrivileges")]
public class RolePrivilege : BaseEntity
{
    [Key]
    public int PrivilegeId { get; set; }

    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;

    public int MenuId { get; set; }
    public Menu Menu { get; set; } = null!;

    public bool CanView { get; set; }
    public bool CanAdd { get; set; }
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public bool CanPrint { get; set; }
}

[Table("AuditLog")]
public class AuditLog
{
    [Key]
    public long AuditId { get; set; }

    public int? UserId { get; set; }

    [Required, MaxLength(30)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(60)]
    public string? TableName { get; set; }

    [MaxLength(40)]
    public string? RecordId { get; set; }

    public string? Details { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("UserRefreshTokens")]
public class UserRefreshToken
{
    [Key]
    public int RefreshTokenId { get; set; }

    public int UserId { get; set; }
    public User User { get; set; } = null!;

    [Required, MaxLength(128)]
    public string TokenHash { get; set; } = string.Empty;

    public DateTime ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("AppLicenses")]
public class AppLicense
{
    [Key]
    public int LicenseId { get; set; }

    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
