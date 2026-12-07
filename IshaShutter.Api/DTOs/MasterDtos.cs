using System.ComponentModel.DataAnnotations;

namespace IshaShutter.Api.DTOs;

public record CustomerDto(
    int CustomerId,
    string CustomerCode,
    string CustomerName,
    string Phone,
    string? AltPhone,
    string? Email,
    string? Gstin,
    string? AddressLine1,
    string? AddressLine2,
    string? City,
    string? State,
    string? StateCode,
    string? Pincode,
    bool IsActive);

public record SaveCustomerRequest(
    [Required, MaxLength(20)] string CustomerCode,
    [Required, MaxLength(150)] string CustomerName,
    [Required, MaxLength(15)] string Phone,
    [MaxLength(15)] string? AltPhone,
    [MaxLength(100)] string? Email,
    [MaxLength(15)] string? Gstin,
    [MaxLength(200)] string? AddressLine1,
    [MaxLength(200)] string? AddressLine2,
    [MaxLength(80)] string? City,
    [MaxLength(80)] string? State,
    [MaxLength(2)] string? StateCode,
    [MaxLength(10)] string? Pincode,
    bool IsActive = true);

public record UnitDto(int UnitId, string UnitName);
public record SaveUnitRequest([Required, MaxLength(30)] string UnitName);

public record ItemDto(
    int ItemId,
    string ItemCode,
    string ItemName,
    string? Description,
    string? HsnCode,
    int UnitId,
    string UnitName,
    decimal DefaultRate,
    decimal GstPercent,
    bool IsAreaBased,
    bool IsActive);

public record SaveItemRequest(
    [Required, MaxLength(30)] string ItemCode,
    [Required, MaxLength(200)] string ItemName,
    [MaxLength(500)] string? Description,
    [MaxLength(10)] string? HsnCode,
    int UnitId,
    decimal DefaultRate,
    decimal GstPercent,
    bool IsAreaBased,
    bool IsActive = true);

public record TermsTemplateDto(
    int TermsId,
    string Title,
    string DocType,
    string TermsText,
    bool IsDefault,
    bool IsActive);

public record SaveTermsTemplateRequest(
    [Required, MaxLength(100)] string Title,
    [Required, MaxLength(10)] string DocType,
    [Required] string TermsText,
    bool IsDefault,
    bool IsActive = true);

public record DocumentSequenceDto(
    int SequenceId,
    string DocType,
    string Prefix,
    string FinYear,
    int LastNumber);

public record SaveDocumentSequenceRequest(
    [Required, MaxLength(10)] string DocType,
    [Required, MaxLength(10)] string Prefix,
    [Required, MaxLength(9)] string FinYear,
    int LastNumber);
