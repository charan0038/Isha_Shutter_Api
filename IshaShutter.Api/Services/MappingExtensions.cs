using IshaShutter.Api.DTOs;
using IshaShutter.Api.Models;

namespace IshaShutter.Api.Services;

public static class MappingExtensions
{
    public static CustomerDto ToDto(this Customer c) => new(
        c.CustomerId,
        c.CustomerCode,
        c.CustomerName,
        c.Phone,
        c.AltPhone,
        c.Email,
        c.Gstin,
        c.AddressLine1,
        c.AddressLine2,
        c.City,
        c.State,
        c.StateCode,
        c.Pincode,
        c.IsActive);

    public static BankAccountDto ToDto(this BankAccount b) => new(
        b.BankAccountId,
        b.CompanyId,
        b.BankName,
        b.AccountName,
        b.AccountNumber,
        b.IfscCode,
        b.Branch,
        b.IsDefault,
        b.IsActive);

    public static CompanyProfileDto ToDto(this CompanyProfile c) => new(
        c.CompanyId,
        c.CompanyName,
        c.Tagline,
        c.Gstin,
        c.AddressLine1,
        c.AddressLine2,
        c.City,
        c.State,
        c.StateCode,
        c.Pincode,
        c.Phone,
        c.Email,
        c.Website,
        c.LogoPath,
        c.SignaturePath,
        c.BankAccounts.OrderByDescending(b => b.IsDefault).ThenBy(b => b.BankAccountId).Select(b => b.ToDto()).ToList());

    public static QuotationListDto ToListDto(this Quotation q) => new(
        q.QuotationId,
        q.QuotNo,
        q.QuotDate,
        q.ValidUntil,
        q.CustomerId,
        q.Customer?.CustomerName ?? "",
        q.Customer?.Phone ?? "",
        q.SubTotal,
        q.DiscountAmount,
        q.CgstAmount,
        q.SgstAmount,
        q.IgstAmount,
        q.RoundOff,
        q.TotalAmount,
        q.Status,
        q.Items.Count);

    public static QuotationDetailDto ToDetailDto(this Quotation q) => new(
        q.QuotationId,
        q.QuotNo,
        q.QuotDate,
        q.ValidUntil,
        q.CustomerId,
        q.Customer.ToDto(),
        q.SubTotal,
        q.DiscountAmount,
        q.CgstAmount,
        q.SgstAmount,
        q.IgstAmount,
        q.RoundOff,
        q.TotalAmount,
        q.Notes,
        q.Status,
        q.Items.OrderBy(i => i.SNo).Select(i => new QuotationItemDto(
            i.QuotationItemId, i.SNo, i.ItemId, i.Material, i.Size, i.Sq, i.Qty, i.Rate, i.GstPercent, i.Amount)).ToList());

    public static InvoiceListDto ToListDto(this Invoice inv) => new(
        inv.InvoiceId,
        inv.InvoiceNo,
        inv.InvoiceDate,
        inv.DueDate,
        inv.QuotationId,
        inv.Quotation?.QuotNo,
        inv.CustomerId,
        inv.Customer?.CustomerName ?? "",
        inv.Customer?.Phone ?? "",
        inv.SubTotal,
        inv.DiscountAmount,
        inv.CgstAmount,
        inv.SgstAmount,
        inv.IgstAmount,
        inv.RoundOff,
        inv.TotalAmount,
        inv.PaidAmount,
        inv.BalanceAmount,
        inv.PaymentStatus,
        inv.Status,
        inv.Items.Count);

    public static InvoiceDetailDto ToDetailDto(this Invoice inv) => new(
        inv.InvoiceId,
        inv.InvoiceNo,
        inv.InvoiceDate,
        inv.DueDate,
        inv.QuotationId,
        inv.Quotation?.QuotNo,
        inv.CustomerId,
        inv.Customer.ToDto(),
        inv.SubTotal,
        inv.DiscountAmount,
        inv.CgstAmount,
        inv.SgstAmount,
        inv.IgstAmount,
        inv.RoundOff,
        inv.TotalAmount,
        inv.PaidAmount,
        inv.BalanceAmount,
        inv.Notes,
        inv.PaymentStatus,
        inv.Status,
        inv.Items.OrderBy(i => i.SNo).Select(i => new InvoiceItemDto(
            i.InvoiceItemId, i.SNo, i.ItemId, i.Material, i.HsnCode, i.Size, i.Sq, i.Qty, i.Rate, i.GstPercent, i.Amount)).ToList(),
        inv.Payments.OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.PaymentId).Select(p => new InvoicePaymentDto(
            p.PaymentId, p.InvoiceId, p.PaymentDate, p.Amount, p.PaymentMode, p.ReferenceNo, p.PaymentType, p.Remarks)).ToList());
}
