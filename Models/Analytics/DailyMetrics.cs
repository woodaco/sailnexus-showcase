using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Analytics;

public class DailyMetrics
{
    public int Id { get; set; }

    [Required]
    public DateTime Date { get; set; }

    public int TotalListings { get; set; }

    public int NewListings { get; set; }

    public int PriceChanges { get; set; }

    [Column(TypeName = "decimal(18,2)")]
    public decimal AveragePrice { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal AverageLength { get; set; }

    public DateTime CreatedDate { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedDate { get; set; } = DateTime.UtcNow;
}
