namespace IshaShutter.Api.Services;

public record LineCalculationInput(decimal? Sq, decimal Qty, decimal Rate, decimal GstPercent);

public record CalculatedTotals(
    decimal SubTotal,
    decimal DiscountAmount,
    decimal CgstAmount,
    decimal SgstAmount,
    decimal IgstAmount,
    decimal RoundOff,
    decimal TotalAmount,
    IReadOnlyList<decimal> LineAmounts);

public static class BillingCalculationService
{
    public static decimal ComputeLineBaseAmount(decimal? sq, decimal qty, decimal rate)
    {
        var effectiveQty = sq.HasValue && sq.Value > 0 ? sq.Value * qty : qty;
        return Math.Round(effectiveQty * rate, 2, MidpointRounding.AwayFromZero);
    }

    public static CalculatedTotals CalculateTotals(
        IEnumerable<LineCalculationInput> lines,
        decimal discountAmount,
        string? companyStateCode,
        string? customerStateCode)
    {
        var lineList = lines.ToList();
        var lineBases = lineList.Select(l => ComputeLineBaseAmount(l.Sq, l.Qty, l.Rate)).ToList();
        var subTotal = lineBases.Sum();
        var discount = Math.Clamp(discountAmount, 0m, subTotal);

        var discountRatio = subTotal > 0 ? (subTotal - discount) / subTotal : 1m;

        decimal totalTax = 0m;
        for (int i = 0; i < lineList.Count; i++)
        {
            var taxableLine = lineBases[i] * discountRatio;
            var lineTax = Math.Round(taxableLine * (lineList[i].GstPercent / 100m), 2, MidpointRounding.AwayFromZero);
            totalTax += lineTax;
        }

        var isInterState = !string.IsNullOrWhiteSpace(companyStateCode)
                           && !string.IsNullOrWhiteSpace(customerStateCode)
                           && !string.Equals(companyStateCode.Trim(), customerStateCode.Trim(), StringComparison.OrdinalIgnoreCase);

        decimal cgst = 0m, sgst = 0m, igst = 0m;
        if (isInterState)
        {
            igst = Math.Round(totalTax, 2, MidpointRounding.AwayFromZero);
        }
        else
        {
            cgst = Math.Round(totalTax / 2m, 2, MidpointRounding.AwayFromZero);
            sgst = Math.Round(totalTax - cgst, 2, MidpointRounding.AwayFromZero);
        }

        var rawTotal = (subTotal - discount) + cgst + sgst + igst;
        var roundedTotal = Math.Round(rawTotal, 0, MidpointRounding.AwayFromZero);
        var roundOff = Math.Round(roundedTotal - rawTotal, 2, MidpointRounding.AwayFromZero);

        return new CalculatedTotals(
            Math.Round(subTotal, 2),
            Math.Round(discount, 2),
            cgst,
            sgst,
            igst,
            roundOff,
            roundedTotal,
            lineBases);
    }
}
