using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Common;

public class AuthenticityComponentBreakdown
{
    [JsonPropertyName("priceReasonableness")]
    [Range(0, 100)]
    public int PriceReasonableness { get; set; }

    [JsonPropertyName("descriptionQuality")]
    [Range(0, 100)]
    public int DescriptionQuality { get; set; }

    [JsonPropertyName("brokerCredibility")]
    [Range(0, 100)]
    public int BrokerCredibility { get; set; }

    [JsonPropertyName("detailConsistency")]
    [Range(0, 100)]
    public int DetailConsistency { get; set; }

    [JsonPropertyName("professionalPresentation")]
    [Range(0, 100)]
    public int ProfessionalPresentation { get; set; }

    [JsonPropertyName("marketAlignment")]
    [Range(0, 100)]
    public int MarketAlignment { get; set; }

    [JsonPropertyName("photoAuthenticity")]
    [Range(0, 100)]
    public int PhotoAuthenticity { get; set; }

    [JsonPropertyName("contactVerifiability")]
    [Range(0, 100)]
    public int ContactVerifiability { get; set; }

    [JsonPropertyName("timelineConsistency")]
    [Range(0, 100)]
    public int TimelineConsistency { get; set; }

    [JsonPropertyName("documentationQuality")]
    [Range(0, 100)]
    public int DocumentationQuality { get; set; }
}