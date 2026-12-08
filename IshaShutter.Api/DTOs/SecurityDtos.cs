using System.ComponentModel.DataAnnotations;

namespace IshaShutter.Api.DTOs;

public record RoleDto(int RoleId, string RoleName, string? Description, bool IsActive);
public record SaveRoleRequest([Required, MaxLength(50)] string RoleName, [MaxLength(200)] string? Description, bool IsActive = true);

public record UserDto(
    int UserId,
    string FullName,
    string UserName,
    string? Email,
    string? Mobile,
    bool IsActive,
    DateTime? LastLoginAt,
    List<int> RoleIds,
    List<string> RoleNames);

public record CreateUserRequest(
    [Required, MaxLength(100)] string FullName,
    [Required, MaxLength(50)] string UserName,
    [MaxLength(100)] string? Email,
    [MaxLength(15)] string? Mobile,
    [Required, MinLength(6)] string Password,
    bool IsActive,
    List<int> RoleIds);

public record UpdateUserRequest(
    [Required, MaxLength(100)] string FullName,
    [MaxLength(100)] string? Email,
    [MaxLength(15)] string? Mobile,
    string? Password,
    bool IsActive,
    List<int> RoleIds);

public record MenuDto(
    int MenuId,
    string MenuCode,
    string MenuName,
    int? ParentId,
    string? RoutePath,
    string? IconName,
    int SortOrder,
    bool IsActive);

public record RolePrivilegeItemDto(
    int MenuId,
    string MenuCode,
    string MenuName,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete,
    bool CanPrint);

public record SaveRolePrivilegesRequest(
    int RoleId,
    List<RolePrivilegeUpdateItem> Privileges);

public record RolePrivilegeUpdateItem(
    int MenuId,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete,
    bool CanPrint);

public record AuditLogDto(
    long AuditId,
    int? UserId,
    string? UserName,
    string Action,
    string? TableName,
    string? RecordId,
    string? Details,
    DateTime CreatedAt);

public record DashboardSummaryDto(
    decimal TotalInvoicedThisMonth,
    decimal TotalCollectedThisMonth,
    decimal TotalOutstandingBalance,
    int ActiveInvoicesCount,
    int OpenQuotationsCount,
    int TotalCustomersCount,
    List<InvoiceListDto> RecentInvoices,
    List<QuotationListDto> RecentQuotations,
    List<MonthlyRevenueDto> MonthlyRevenue,
    int TotalItemsCount = 0,
    decimal TotalQuotedThisMonth = 0m);

public record MonthlyRevenueDto(string Month, decimal Invoiced, decimal Collected, decimal Quoted = 0m);
