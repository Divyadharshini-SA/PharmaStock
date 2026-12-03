using System.ComponentModel.DataAnnotations;

namespace PharmaStock.Shared.Validation;

/// <summary>
/// Custom ValidationAttribute ensuring a date (such as ExpiryDate) is strictly in the future
/// relative to today (UTC date) or optionally allows today.
/// </summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field, AllowMultiple = false)]
public sealed class FutureDateAttribute : ValidationAttribute
{
    public bool AllowToday { get; set; }

    public FutureDateAttribute()
    {
        ErrorMessage = "The date must be in the future.";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
        {
            return ValidationResult.Success;
        }

        DateOnly date = value switch
        {
            DateOnly d => d,
            DateTime dt => DateOnly.FromDateTime(dt),
            _ => throw new InvalidOperationException("FutureDateAttribute only supports DateOnly and DateTime properties.")
        };

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        bool valid = AllowToday ? date >= today : date > today;

        return valid
            ? ValidationResult.Success
            : new ValidationResult(FormatErrorMessage(validationContext.DisplayName));
    }
}
