
namespace SailNexus.DTOs.Common;

public class AuthenticityRedFlagAnalysis
{
    public List<PriceRedFlag> PriceRedFlags { get; set; } = new();

    public List<DescriptionRedFlag> DescriptionRedFlags { get; set; } = new();

    public List<BrokerRedFlag> BrokerRedFlags { get; set; } = new();

    public List<PhotoRedFlag> PhotoRedFlags { get; set; } = new();

    public List<LocationRedFlag> LocationRedFlags { get; set; } = new();

    public List<ContactRedFlag> ContactRedFlags { get; set; } = new();

    public List<TimelineRedFlag> TimelineRedFlags { get; set; } = new();

    public List<BehavioralRedFlag> BehavioralRedFlags { get; set; } = new();
}