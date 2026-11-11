using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace SailNexus.Models.Ownership;

public class LienRecord
{
    public int Id { get; set; }

    [MaxLength(200)]
    public string LienHolder { get; set; } = "";

    [Column(TypeName = "decimal(18,2)")]
    public decimal LienAmount { get; set; }

    public DateTime LienDate { get; set; }

    public DateTime? ReleaseDate { get; set; }

    public bool IsReleased { get; set; } = false;

    public string? Notes { get; set; }
}
