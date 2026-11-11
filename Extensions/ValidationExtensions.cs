using FluentValidation;
using FluentValidation.Results;
using Microsoft.AspNetCore.Mvc;
using SailNexus.Filters;
using System.ComponentModel.DataAnnotations;
using ValidationException = FluentValidation.ValidationException;

namespace SailNexus.Extensions;

public static class ValidationExtensions
{
    /// <summary>
    /// Registers every <see cref="IValidator"/> in the SailNexus assembly.
    /// Anchored on <see cref="SailNexus.Validators.Python.SemanticAnalysisWriteRequestValidator"/>
    /// to scope the assembly scan to this project; FluentValidation picks up
    /// every concrete validator from there.
    /// </summary>
    public static IServiceCollection AddFluentValidators(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<
            SailNexus.Validators.Python.SemanticAnalysisWriteRequestValidator>();
        return services;
    }

    public static IServiceCollection AddValidationServices(this IServiceCollection services)
    {
        services.Configure<MvcOptions>(options =>
        {
            options.Filters.Add<ValidationFilter>();
            options.Filters.Add<SecurityHeadersFilter>();
            options.Filters.Add<InputSanitizationFilter>();
        });

        services.Configure<ApiBehaviorOptions>(options =>
        {
            options.SuppressModelStateInvalidFilter = true;
        });

        return services;
    }

    public static void ValidateAndThrow(this object obj)
    {
        var context = new ValidationContext(obj);
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

        if (!Validator.TryValidateObject(obj, context, results, true))
        {
            var failures = results.Where(r => r.ErrorMessage != null)
                .Select(r => new ValidationFailure(r.MemberNames.FirstOrDefault() ?? "Unknown", r.ErrorMessage!))
                .ToList();
            throw new ValidationException(failures);
        }
    }

    public static (bool IsValid, List<System.ComponentModel.DataAnnotations.ValidationResult> Errors) Validate(this object obj)
    {
        var context = new ValidationContext(obj);
        var results = new List<System.ComponentModel.DataAnnotations.ValidationResult>();

        var isValid = Validator.TryValidateObject(obj, context, results, true);
        return (isValid, results);
    }

    public static bool ContainsSqlInjection(this string input)
    {
        if (string.IsNullOrEmpty(input))
            return false;

        var sqlInjectionPatterns = new[]
        {
            "union select", "drop table", "delete from", "insert into",
            "update set", "alter table", "create table", "exec ", "execute ",
            "sp_", "xp_", "--", "/*", "*/", "@@", "char(", "nchar(",
            "varchar(", "nvarchar(", "alter(", "begin(", "cast(", "convert(",
            "cursor(", "declare(", "end(", "exec(", "fetch(", "kill(", "open(",
            "select(", "sys", "table_", "information_schema"
        };

        var lowerInput = input.ToLower();
        return sqlInjectionPatterns.Any(pattern => lowerInput.Contains(pattern));
    }

    public static bool IsValidEmail(this string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return false;

        try
        {
            var addr = new System.Net.Mail.MailAddress(email);
            return addr.Address == email;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool IsValidPhoneNumber(this string phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return false;

        var digits = new string(phone.Where(char.IsDigit).ToArray());

        // US format with or without country code.
        return digits.Length == 10 || (digits.Length == 11 && digits.StartsWith("1"));
    }

    public static bool IsValidUrl(this string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return false;

        return Uri.TryCreate(url, UriKind.Absolute, out var result) &&
               (result.Scheme == "http" || result.Scheme == "https");
    }

    public static bool IsSafeString(this string input)
    {
        if (string.IsNullOrEmpty(input))
            return true;

        var dangerousPatterns = new[]
        {
            "<script", "</script", "javascript:", "vbscript:", "data:",
            "eval(", "alert(", "confirm(", "prompt(", "document.cookie",
            "document.write", "innerHTML", "outerHTML", "location.href",
            "window.open", "setTimeout", "setInterval"
        };

        var lowerInput = input.ToLower();
        return !dangerousPatterns.Any(pattern => lowerInput.Contains(pattern));
    }

    public static bool IsValidBoatPrice(this decimal price, decimal minPrice = 1000, decimal maxPrice = 50000000)
    {
        return price >= minPrice && price <= maxPrice;
    }

    public static bool IsValidBoatLength(this decimal length, decimal minLength = 10, decimal maxLength = 300)
    {
        return length >= minLength && length <= maxLength;
    }

    public static bool IsValidBoatYear(this int year)
    {
        return year >= 1900 && year <= DateTime.Now.Year + 2;
    }

    public static bool ContainsReservedWords(this string input)
    {
        if (string.IsNullOrWhiteSpace(input))
            return false;

        var reservedWords = new[]
        {
            "admin", "administrator", "system", "root", "superuser",
            "test", "demo", "api", "www", "mail", "email", "support",
            "help", "info", "contact", "null", "undefined", "true", "false"
        };

        var lowerInput = input.ToLower().Trim();
        return reservedWords.Contains(lowerInput);
    }

    public static (bool IsValid, List<string> Issues) ValidatePasswordStrength(this string password)
    {
        var issues = new List<string>();

        if (string.IsNullOrEmpty(password))
        {
            issues.Add("Password is required");
            return (false, issues);
        }

        if (password.Length < 8)
            issues.Add("Password must be at least 8 characters long");

        if (!password.Any(char.IsUpper))
            issues.Add("Password must contain at least one uppercase letter");

        if (!password.Any(char.IsLower))
            issues.Add("Password must contain at least one lowercase letter");

        if (!password.Any(char.IsDigit))
            issues.Add("Password must contain at least one number");

        if (!password.Any(c => "!@#$%^&*()_+-=[]{}|;:,.<>?".Contains(c)))
            issues.Add("Password must contain at least one special character");

        var commonPasswords = new[]
        {
            "password", "123456", "123456789", "qwerty", "abc123",
            "password123", "admin", "letmein", "welcome", "monkey"
        };

        if (commonPasswords.Contains(password.ToLower()))
            issues.Add("Password is too common");

        return (issues.Count == 0, issues);
    }

    public static bool IsSafeFileUpload(this IFormFile file, string[]? allowedExtensions = null, long maxSizeBytes = 5 * 1024 * 1024)
    {
        if (file == null || file.Length == 0)
            return false;

        if (file.Length > maxSizeBytes)
            return false;

        var extension = Path.GetExtension(file.FileName)?.ToLower();
        if (string.IsNullOrEmpty(extension))
            return false;

        allowedExtensions ??= new[] { ".jpg", ".jpeg", ".png", ".gif", ".pdf", ".doc", ".docx" };

        if (!allowedExtensions.Contains(extension))
            return false;

        var fileName = Path.GetFileName(file.FileName);
        if (fileName.Contains("..") || fileName.Contains("/") || fileName.Contains("\\"))
            return false;

        return true;
    }
}
