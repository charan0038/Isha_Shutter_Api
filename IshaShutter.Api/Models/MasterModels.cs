using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IshaShutter.Api.Models;

[Table("Customers")]
public class Customer : BaseEntity
{
    [Key]
    public int CustomerId { get; set; }

    [Required, MaxLength(20)]
    public string CustomerCode { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string CustomerName { get; set; } = string.Empty;

    [Required, MaxLength(15)]
    public string Phone { get; set; } = string.Empty;

    [MaxLength(15)]
    public string? AltPhone { get; set; }

    [MaxLength(100)]
    public string? Email { get; set; }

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

    public bool IsActive { get; set; } = true;
}

[Table("Units")]
public class Unit : BaseEntity
{
    [Key]
    public int UnitId { get; set; }

    [Required, MaxLength(30)]
    public string UnitName { get; set; } = string.Empty;

    public ICollection<Item> Items { get; set; } = new List<Item>();
}

[Table("Items")]
public class Item : BaseEntity
{
    [Key]
    public int ItemId { get; set; }

    [Required, MaxLength(30)]
    public string ItemCode { get; set; } = string.Empty;

    [Required, MaxLength(200)]
    public string ItemName { get; set; } = string.Empty;

    [MaxLength(500)]
    public string? Description { get; set; }

    [MaxLength(10)]
    public string? HsnCode { get; set; }

    public int UnitId { get; set; }
    public Unit Unit { get; set; } = null!;

    [Column(TypeName = "decimal(18,2)")]
    public decimal DefaultRate { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal GstPercent { get; set; } = 18;

    public bool IsAreaBased { get; set; }
    public bool IsActive { get; set; } = true;
}

[Table("TermsTemplates")]
public class TermsTemplate : BaseEntity
{
    [Key]
    public int TermsId { get; set; }

    [Required, MaxLength(100)]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(10)]
    public string DocType { get; set; } = "QUOTATION";

    [Required]
    public string TermsText { get; set; } = string.Empty;

    public bool IsDefault { get; set; }
    public bool IsActive { get; set; } = true;
}

[Table("DocumentSequence")]
public class DocumentSequence : BaseEntity
{
    [Key]
    public int SequenceId { get; set; }

    [Required, MaxLength(10)]
    public string DocType { get; set; } = string.Empty;

    [Required, MaxLength(10)]
    public string Prefix { get; set; } = string.Empty;

    [Required, MaxLength(9)]
    public string FinYear { get; set; } = string.Empty;

    public int LastNumber { get; set; }
}
