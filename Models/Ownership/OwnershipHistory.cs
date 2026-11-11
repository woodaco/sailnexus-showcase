using SailNexus.Models.Listings;

namespace SailNexus.Models.Ownership;

public class OwnershipHistory
{
    public int Id { get; set; }

    public int BoatId { get; set; }

    public virtual Boat? Boat { get; set; }

    public List<OwnershipRecord> Owners { get; set; } = new();

    public TitleStatus CurrentTitleStatus { get; set; }

    public List<LienRecord> LienHistory { get; set; } = new();

    public DateTime LastUpdated { get; set; } = DateTime.UtcNow;
}
