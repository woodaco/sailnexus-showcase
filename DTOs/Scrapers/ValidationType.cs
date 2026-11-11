namespace SailNexus.DTOs.Scrapers;

public enum ValidationType
{
    Required,
    RegexMatch,
    NumericRange,
    StringLength,
    AllowedValues,
    EmailFormat,
    UrlFormat,
    PhoneFormat,
    DateFormat,
    PriceFormat,
    RangeCheck,
    NotEmpty
}