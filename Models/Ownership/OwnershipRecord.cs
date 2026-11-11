using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Ownership;

public class OwnershipRecord
{
    public int Id { get; set; }

    [MaxLength(200)]
    public string OwnerName { get; set; } = "";

    public DateTime PurchaseDate { get; set; }

    public DateTime? SaleDate { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? PurchasePrice { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal? SalePrice { get; set; }

    public string? OwnershipType { get; set; }

    public string? Notes { get; set; }
}
