
namespace SailNexus.DTOs.Boats;

public class CommunicationStrategy
{
    public string CommunicationStyle { get; set; } = "";

    public List<string> KeyMessages { get; set; } = new();

    public string ChannelPreference { get; set; } = "";

    public string TimingStrategy { get; set; } = "";

    public List<string> BodyLanguage { get; set; } = new();

    public List<string> ActiveListening { get; set; } = new();
}