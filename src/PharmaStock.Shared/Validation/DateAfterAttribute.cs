using System.ComponentModel.DataAnnotations;

namespace PharmaStock.Shared.Validation;

/// <summary>
/// Validates that a date property is strictly after another comparison date property
/// (e.g., ExpiryDate > ManufacturingDate).
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false)]
public sealed class DateAfterAttribute : ValidationAttribute
{
    private readonly string _comparisonProperty;

    public DateAfterAttribute(string comparisonProperty)
    {
        _comparisonProperty = comparisonProperty;
        ErrorMessage = $"The date must be after {comparisonProperty}.";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null)
        {
            return ValidationResult.Success;
        }

        var comparisonProp = validationContext.ObjectType.GetProperty(_comparisonProperty);
        if (comparisonProp is null)
        {
            return new ValidationResult($"Unknown property: {_comparisonProperty}");
        }

        var comparisonValue = comparisonProp.GetValue(validationContext.ObjectInstance);
        if (comparisonValue is null)
        {
            return ValidationResult.Success;
        }

        var current = ToDateOnly(value);
        var other = ToDateOnly(comparisonValue);

        return current > other
            ? ValidationResult.Success
            : new ValidationResult(FormatErrorMessage(validationContext.DisplayName));
    }

    private static DateOnly ToDateOnly(object val) => val switch
    {
        DateOnly d => d,
        DateTime dt => DateOnly.FromDateTime(dt),
        _ => throw new InvalidOperationException("DateAfterAttribute supports DateOnly and DateTime.")
    };
}
