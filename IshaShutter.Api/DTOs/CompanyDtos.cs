using System.ComponentModel.DataAnnotations;

namespace IshaShutter.Api.DTOs;

public record CompanyProfileDto(
    int CompanyId,
    string CompanyName,
    string? Tagline,
    string? Gstin,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? StateCode,
    string? Pincode,
    string? Phone,
    string? Email,
    string? Website,
    string? LogoPath,
    string? SignaturePath,
    List<BankAccountDto> BankAccounts);

public record SaveCompanyProfileRequest(
    [Required, MaxLength(150)] string CompanyName,
    [MaxLength(200)] string? Tagline,
    [MaxLength(15)] string? Gstin,
    [MaxLength(200)] string? AddressLine1,
    [MaxLength(200)] string? AddressLine2,
    [MaxLength(80)] string? City,
    [MaxLength(80)] string? State,
    [MaxLength(2)] string? StateCode,
    [MaxLength(10)] string? Pincode,
    [MaxLength(20)] string? Phone,
    [MaxLength(100)] string? Email,
    [MaxLength(100)] string? Website,
    [MaxLength(300)] string? LogoPath,
    [MaxLength(300)] string? SignaturePath);

public record BankAccountDto(
    int BankAccountId,
    int CompanyId,
    string BankName,
    string AccountName,
    string AccountNumber,
    string IfscCode,
    string? Branch,
    bool IsDefault,
    bool IsActive);

public record SaveBankAccountRequest(
    [Required, MaxLength(100)] string BankName,
    [Required, MaxLength(100)] string AccountName,
    [Required, MaxLength(30)] string AccountNumber,
    [Required, MaxLength(15)] string IfscCode,
    [MaxLength(100)] string? Branch,
    bool IsDefault = true,
    bool IsActive = true);
