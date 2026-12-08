using System.ComponentModel.DataAnnotations;

namespace IshaShutter.Api.DTOs;

public record LoginRequest([Required] string UserName, [Required] string Password);

public record RefreshTokenRequest([Required] string RefreshToken);

public record LogoutRequest(string? RefreshToken);

public record ChangePasswordRequest([Required] string CurrentPassword, [Required, MinLength(6)] string NewPassword);

public record ForgotPasswordRequest(
    [Required] string UserName,
    [Required] string Contact,
    [Required, MinLength(6)] string NewPassword);

public record UserMenuPrivilegeDto(
    int MenuId,
    string MenuCode,
    string MenuName,
    int? ParentId,
    string? RoutePath,
    string? IconName,
    int SortOrder,
    bool CanView,
    bool CanAdd,
    bool CanEdit,
    bool CanDelete,
    bool CanPrint);

public record AuthUserDto(
    int UserId,
    string FullName,
    string UserName,
    string? Email,
    string? Mobile,
    List<string> Roles,
    List<UserMenuPrivilegeDto> Menus);

public record LoginResponse(
    string Token,
    DateTime ExpiresAt,
    string RefreshToken,
    DateTime RefreshTokenExpiresAt,
    AuthUserDto User);
