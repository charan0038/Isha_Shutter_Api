using System.ComponentModel.DataAnnotations;

namespace IshaShutter.Api.DTOs;

public record QuotationItemDto(
    int QuotationItemId,
    int SNo,
    int? ItemId,
    string Material,
    string? Size,
    decimal? Sq,
    decimal Qty,
    decimal Rate,
    decimal GstPercent,
    decimal Amount);

public record QuotationListDto(
    int QuotationId,
    string QuotNo,
    DateOnly QuotDate,
    DateOnly? ValidUntil,
    int CustomerId,
    string CustomerName,
    string CustomerPhone,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal RoundOff,
    decimal TotalAmount,
    string Status,
    int ItemCount);

public record QuotationDetailDto(
    int QuotationId,
    string QuotNo,
    DateOnly QuotDate,
    DateOnly? ValidUntil,
    int CustomerId,
    CustomerDto Customer,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal RoundOff,
    decimal TotalAmount,
    string? Notes,
    string Status,
    List<QuotationItemDto> Items);

public record SaveQuotationItemRequest(
    int SNo,
    int? ItemId,
    [Required, MaxLength(300)] string Material,
    [MaxLength(50)] string? Size,
    decimal? Sq,
    decimal Qty,
    decimal Rate,
    decimal GstPercent);

public record SaveQuotationRequest(
    [MaxLength(20)] string? QuotNo,
    DateOnly QuotDate,
    DateOnly? ValidUntil,
    int CustomerId,
    decimal DiscountAmount,
    string? Notes,
    [MaxLength(15)] string Status,
    [MinLength(1)] List<SaveQuotationItemRequest> Items);

public record UpdateQuotationStatusRequest([Required, MaxLength(15)] string Status);

public record InvoiceItemDto(
    int InvoiceItemId,
    int SNo,
    int? ItemId,
    string Material,
    string? HsnCode,
    string? Size,
    decimal? Sq,
    decimal Qty,
    decimal Rate,
    decimal GstPercent,
    decimal Amount);

public record InvoicePaymentDto(
    int PaymentId,
    int InvoiceId,
    DateOnly PaymentDate,
    decimal Amount,
    string PaymentMode,
    string? ReferenceNo,
    string PaymentType,
    string? Remarks);

public record InvoiceListDto(
    int InvoiceId,
    string InvoiceNo,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    int? QuotationId,
    string? QuotNo,
    int CustomerId,
    string CustomerName,
    string CustomerPhone,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal RoundOff,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal BalanceAmount,
    string PaymentStatus,
    string Status,
    int ItemCount);

public record InvoiceDetailDto(
    int InvoiceId,
    string InvoiceNo,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    int? QuotationId,
    string? QuotNo,
    int CustomerId,
    CustomerDto Customer,
    decimal SubTotal,
    decimal DiscountAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal RoundOff,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal BalanceAmount,
    string? Notes,
    string PaymentStatus,
    string Status,
    List<InvoiceItemDto> Items,
    List<InvoicePaymentDto> Payments);

public record SaveInvoiceItemRequest(
    int SNo,
    int? ItemId,
    [Required, MaxLength(300)] string Material,
    [MaxLength(10)] string? HsnCode,
    [MaxLength(50)] string? Size,
    decimal? Sq,
    decimal Qty,
    decimal Rate,
    decimal GstPercent);

public record SaveInvoiceRequest(
    [MaxLength(20)] string? InvoiceNo,
    DateOnly InvoiceDate,
    DateOnly? DueDate,
    int? QuotationId,
    int CustomerId,
    decimal DiscountAmount,
    string? Notes,
    [MinLength(1)] List<SaveInvoiceItemRequest> Items);

public record AddInvoicePaymentRequest(
    DateOnly PaymentDate,
    [Range(0.01, double.MaxValue)] decimal Amount,
    [Required, MaxLength(15)] string PaymentMode,
    [MaxLength(50)] string? ReferenceNo,
    [Required, MaxLength(10)] string PaymentType,
    [MaxLength(200)] string? Remarks);

public record ConvertToInvoiceRequest(
    DateOnly? InvoiceDate,
    DateOnly? DueDate,
    string? Notes);
