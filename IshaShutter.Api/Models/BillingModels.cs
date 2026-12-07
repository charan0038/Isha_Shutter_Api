using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace IshaShutter.Api.Models;

[Table("Quotations")]
public class Quotation : BaseEntity
{
    [Key]
    public int QuotationId { get; set; }

    [Required, MaxLength(20)]
    public string QuotNo { get; set; } = string.Empty;

    public DateOnly QuotDate { get; set; }
    public DateOnly? ValidUntil { get; set; }

    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    [Column(TypeName = "decimal(18,2)")]
    public decimal SubTotal { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal CgstAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal SgstAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal IgstAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal RoundOff { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    public string? Notes { get; set; }

    [Required, MaxLength(15)]
    public string Status { get; set; } = "DRAFT";

    public ICollection<QuotationItem> Items { get; set; } = new List<QuotationItem>();
}

[Table("QuotationItems")]
public class QuotationItem : BaseEntity
{
    [Key]
    public int QuotationItemId { get; set; }

    public int QuotationId { get; set; }
    public Quotation Quotation { get; set; } = null!;

    public int SNo { get; set; }
    public int? ItemId { get; set; }
    public Item? Item { get; set; }

    [Required, MaxLength(300)]
    public string Material { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? Size { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal? Sq { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Qty { get; set; } = 1;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Rate { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal GstPercent { get; set; } = 18;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }
}

[Table("Invoices")]
public class Invoice : BaseEntity
{
    [Key]
    public int InvoiceId { get; set; }

    [Required, MaxLength(20)]
    public string InvoiceNo { get; set; } = string.Empty;

    public DateOnly InvoiceDate { get; set; }
    public DateOnly? DueDate { get; set; }

    public int? QuotationId { get; set; }
    public Quotation? Quotation { get; set; }

    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;

    [Column(TypeName = "decimal(18,2)")]
    public decimal SubTotal { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal DiscountAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal CgstAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal SgstAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal IgstAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal RoundOff { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal TotalAmount { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal PaidAmount { get; set; }

    [DatabaseGenerated(DatabaseGeneratedOption.Computed)]
    [Column(TypeName = "decimal(18,2)")]
    public decimal BalanceAmount { get; private set; }

    public string? Notes { get; set; }

    [Required, MaxLength(10)]
    public string PaymentStatus { get; set; } = "UNPAID";

    [Required, MaxLength(10)]
    public string Status { get; set; } = "ACTIVE";

    public ICollection<InvoiceItem> Items { get; set; } = new List<InvoiceItem>();
    public ICollection<InvoicePayment> Payments { get; set; } = new List<InvoicePayment>();
}

[Table("InvoiceItems")]
public class InvoiceItem : BaseEntity
{
    [Key]
    public int InvoiceItemId { get; set; }

    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;

    public int SNo { get; set; }
    public int? ItemId { get; set; }
    public Item? Item { get; set; }

    [Required, MaxLength(300)]
    public string Material { get; set; } = string.Empty;

    [MaxLength(10)]
    public string? HsnCode { get; set; }

    [MaxLength(50)]
    public string? Size { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal? Sq { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Qty { get; set; } = 1;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Rate { get; set; }

    [Column(TypeName = "decimal(5,2)")]
    public decimal GstPercent { get; set; } = 18;

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }
}

[Table("InvoicePayments")]
public class InvoicePayment : BaseEntity
{
    [Key]
    public int PaymentId { get; set; }

    public int InvoiceId { get; set; }
    public Invoice Invoice { get; set; } = null!;

    public DateOnly PaymentDate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }

    [Required, MaxLength(15)]
    public string PaymentMode { get; set; } = "CASH";

    [MaxLength(50)]
    public string? ReferenceNo { get; set; }

    [Required, MaxLength(10)]
    public string PaymentType { get; set; } = "ADVANCE";

    [MaxLength(200)]
    public string? Remarks { get; set; }
}
