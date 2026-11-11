using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace SailNexus.Attributes;

public class ValidPriceAttribute : ValidationAttribute
{
    private readonly decimal _minPrice;
    private readonly decimal _maxPrice;

    public ValidPriceAttribute(double minPrice = 1000, double maxPrice = 50000000)
    {
        _minPrice = (decimal)minPrice;
        _maxPrice = (decimal)maxPrice;
        ErrorMessage = $"Price must be between ${_minPrice:N0} and ${_maxPrice:N0}";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        if (value is decimal price)
        {
            if (price < _minPrice || price > _maxPrice)
            {
                return new ValidationResult(ErrorMessage);
            }
        }

        return ValidationResult.Success;
    }
}

public class ValidBoatLengthAttribute : ValidationAttribute
{
    private readonly decimal _minLength;
    private readonly decimal _maxLength;

    public ValidBoatLengthAttribute(double minLength = 10, double maxLength = 300)
    {
        _minLength = (decimal)minLength;
        _maxLength = (decimal)maxLength;
        ErrorMessage = $"Boat length must be between {_minLength} and {_maxLength} feet";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        if (value is decimal length)
        {
            if (length < _minLength || length > _maxLength)
            {
                return new ValidationResult(ErrorMessage);
            }
        }

        return ValidationResult.Success;
    }
}

public class ValidBoatYearAttribute : ValidationAttribute
{
    private readonly int _minYear;
    private readonly int _maxYear;

    public ValidBoatYearAttribute(int minYear = 1900)
    {
        _minYear = minYear;
        _maxYear = DateTime.Now.Year + 2;
        ErrorMessage = $"Boat year must be between {_minYear} and {_maxYear}";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        if (value is int year)
        {
            if (year < _minYear || year > _maxYear)
            {
                return new ValidationResult(ErrorMessage);
            }
        }

        return ValidationResult.Success;
    }
}

public class ValidEmailAttribute : ValidationAttribute
{
    private static readonly Regex EmailRegex = new Regex(
        @"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public ValidEmailAttribute()
    {
        ErrorMessage = "Please enter a valid email address";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null || string.IsNullOrWhiteSpace(value.ToString()))
            return ValidationResult.Success;

        if (!EmailRegex.IsMatch(value.ToString()!))
        {
            return new ValidationResult(ErrorMessage);
        }

        return ValidationResult.Success;
    }
}

public class ValidPhoneAttribute : ValidationAttribute
{
    private static readonly Regex PhoneRegex = new Regex(
        @"^(\+1\s?)?(\([0-9]{3}\)|[0-9]{3})[\s\-]?[0-9]{3}[\s\-]?[0-9]{4}$",
        RegexOptions.Compiled);

    public ValidPhoneAttribute()
    {
        ErrorMessage = "Please enter a valid phone number (e.g., (555) 123-4567)";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null || string.IsNullOrWhiteSpace(value.ToString()))
            return ValidationResult.Success;

        if (!PhoneRegex.IsMatch(value.ToString()!))
        {
            return new ValidationResult(ErrorMessage);
        }

        return ValidationResult.Success;
    }
}

public class ValidUrlAttribute : ValidationAttribute
{
    public ValidUrlAttribute()
    {
        ErrorMessage = "Please enter a valid URL";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null || string.IsNullOrWhiteSpace(value.ToString()))
            return ValidationResult.Success;

        if (!Uri.TryCreate(value.ToString(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != "http" && uri.Scheme != "https"))
        {
            return new ValidationResult(ErrorMessage);
        }

        return ValidationResult.Success;
    }
}

public class SafeContentAttribute : ValidationAttribute
{
    private static readonly string[] DangerousPatterns = {
        "<script", "</script", "javascript:", "vbscript:", "onload=", "onerror=",
        "eval(", "alert(", "confirm(", "prompt(", "document.cookie", "document.write"
    };

    public SafeContentAttribute()
    {
        ErrorMessage = "Content contains potentially unsafe elements";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        if (value is string str)
        {
            return ContainsDangerousContent(str)
                ? new ValidationResult(ErrorMessage)
                : ValidationResult.Success;
        }

        if (value is System.Collections.IEnumerable enumerable)
        {
            foreach (var item in enumerable)
            {
                if (item is string element && ContainsDangerousContent(element))
                {
                    return new ValidationResult(ErrorMessage);
                }
            }

            return ValidationResult.Success;
        }

        return ContainsDangerousContent(value.ToString() ?? "")
            ? new ValidationResult(ErrorMessage)
            : ValidationResult.Success;
    }

    private static bool ContainsDangerousContent(string content)
    {
        var lowered = content.ToLowerInvariant();
        foreach (var pattern in DangerousPatterns)
        {
            if (lowered.Contains(pattern))
            {
                return true;
            }
        }
        return false;
    }
}

public class MinItemsAttribute : ValidationAttribute
{
    private readonly int _minItems;

    public MinItemsAttribute(int minItems)
    {
        _minItems = minItems;
        ErrorMessage = $"Must have at least {_minItems} item(s)";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        if (value is System.Collections.ICollection collection)
        {
            if (collection.Count < _minItems)
            {
                return new ValidationResult(ErrorMessage);
            }
        }

        return ValidationResult.Success;
    }
}

public class NotReservedWordAttribute : ValidationAttribute
{
    private static readonly string[] ReservedWords = {
        "admin", "administrator", "system", "root", "superuser", "test", "demo",
        "api", "www", "mail", "email", "support", "help", "info", "contact",
        "null", "undefined", "true", "false"
    };

    public NotReservedWordAttribute()
    {
        ErrorMessage = "This name is reserved and cannot be used";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        var word = value.ToString()?.ToLower() ?? "";

        if (ReservedWords.Contains(word))
        {
            return new ValidationResult(ErrorMessage);
        }

        return ValidationResult.Success;
    }
}

public class NotFutureDateAttribute : ValidationAttribute
{
    public NotFutureDateAttribute()
    {
        ErrorMessage = "Date cannot be in the future";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null) return ValidationResult.Success;

        if (value is DateTime date && date > DateTime.Now)
        {
            return new ValidationResult(ErrorMessage);
        }

        if (value is DateTimeOffset dateOffset && dateOffset > DateTimeOffset.Now)
        {
            return new ValidationResult(ErrorMessage);
        }

        return ValidationResult.Success;
    }
}

public class StrongPasswordAttribute : ValidationAttribute
{
    public int MinLength { get; set; } = 8;
    public bool RequireUppercase { get; set; } = true;
    public bool RequireLowercase { get; set; } = true;
    public bool RequireDigit { get; set; } = true;
    public bool RequireSpecialChar { get; set; } = true;

    public StrongPasswordAttribute()
    {
        ErrorMessage = "Password must meet security requirements";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value == null || string.IsNullOrWhiteSpace(value.ToString()))
            return ValidationResult.Success;

        var password = value.ToString()!;
        var errors = new List<string>();

        if (password.Length < MinLength)
            errors.Add($"at least {MinLength} characters");

        if (RequireUppercase && !password.Any(char.IsUpper))
            errors.Add("an uppercase letter");

        if (RequireLowercase && !password.Any(char.IsLower))
            errors.Add("a lowercase letter");

        if (RequireDigit && !password.Any(char.IsDigit))
            errors.Add("a number");

        if (RequireSpecialChar && !password.Any(c => "!@#$%^&*()_+-=[]{}|;:,.<>?".Contains(c)))
            errors.Add("a special character");

        if (errors.Any())
        {
            return new ValidationResult($"Password must contain {string.Join(", ", errors)}");
        }

        return ValidationResult.Success;
    }
}