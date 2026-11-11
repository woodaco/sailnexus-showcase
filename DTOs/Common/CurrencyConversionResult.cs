namespace SailNexus.DTOs.Common;

public class CurrencyConversionResult
{
    public decimal OriginalAmount { get; set; }
    public string FromCurrency { get; set; } = "";
    public string ToCurrency { get; set; } = "";
    public decimal ConvertedAmount { get; set; }
    public decimal ExchangeRate { get; set; }
    public DateTime RateDate { get; set; }
    public string Provider { get; set; } = "";
}