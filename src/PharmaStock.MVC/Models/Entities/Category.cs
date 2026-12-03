using System.ComponentModel.DataAnnotations;

namespace PharmaStock.MVC.Models.Entities;

public class Category : AuditableEntity
{
    public int Id { get; set; }

    [Required, StringLength(100)]
    public string Name { get; set; } = string.Empty;

    [StringLength(300)]
    public string? Description { get; set; }

    public ICollection<Medicine> Medicines { get; set; } = new List<Medicine>();
}
