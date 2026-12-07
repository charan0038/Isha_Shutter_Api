using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IshaShutter.Api.Models;

[Table("CompanyProfile")]
public class CompanyProfile : BaseEntity
{
    [Key]
    public int CompanyId { get; set; }

    [Required, MaxLength(150)]
    public string CompanyName { get; set; } = string.Empty;

    [MaxLength(200)]
    public string? Tagline { get; set; }

    [MaxLength(15)]
    public string? Gstin { get; set; }

    [MaxLength(200)]
    public string? AddressLine1 { get; set; }

    [MaxLength(200)]
    public string? AddressLine2 { get; set; }

    [MaxLength(80)]
    public string? City { get; set; }

    [MaxLength(80)]
    public string? State { get; set; }

    [MaxLength(2)]
    public string? StateCode { get; set; }

    [MaxLength(10)]
    public string? Pincode { get; set; }

    [MaxLength(20)]
    public string? Phone { get; set; }

    [MaxLength(100)]
    public string? Email { get; set; }

    [MaxLength(100)]
    public string? Website { get; set; }

    [MaxLength(300)]
    public string? LogoPath { get; set; }

    [MaxLength(300)]
    public string? SignaturePath { get; set; }

    public ICollection<BankAccount> BankAccounts { get; set; } = new List<BankAccount>();
}

[Table("BankAccount")]
public class BankAccount : BaseEntity
{
    [Key]
    public int BankAccountId { get; set; }

    public int CompanyId { get; set; }
    public CompanyProfile Company { get; set; } = null!;

    [Required, MaxLength(100)]
    public string BankName { get; set; } = string.Empty;

    [Required, MaxLength(100)]
    public string AccountName { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    public string AccountNumber { get; set; } = string.Empty;

    [Required, MaxLength(15)]
    public string IfscCode { get; set; } = string.Empty;

    [MaxLength(100)]
    public string? Branch { get; set; }

    public bool IsDefault { get; set; } = true;
    public bool IsActive { get; set; } = true;
}
