namespace PharmaStock.MVC.Models.Entities;

/// <summary>
/// Base auditable entity providing UTC creation and modification timestamps.
/// </summary>
public abstract class AuditableEntity
{
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}
