
using System.Text.Json.Serialization;

namespace SailNexus.DTOs.Scrapers
{
    public class DatalasticVesselDataDto
    {
        [JsonPropertyName("name")]
        public string Name { get; set; } = string.Empty;

        [JsonPropertyName("imo")]
        public string Imo { get; set; } = string.Empty;

        [JsonPropertyName("mmsi")]
        public string Mmsi { get; set; } = string.Empty;

        [JsonPropertyName("callsign")]
        public string Callsign { get; set; } = string.Empty;

        [JsonPropertyName("flag")]
        public string Flag { get; set; } = string.Empty;

        [JsonPropertyName("type")]
        public string Type { get; set; } = string.Empty;

        [JsonPropertyName("type_specific")]
        public string TypeSpecific { get; set; } = string.Empty;

        [JsonPropertyName("length")]
        public double Length { get; set; }

        [JsonPropertyName("beam")]
        public double Beam { get; set; }

        [JsonPropertyName("draught")]
        public double Draught { get; set; }

        [JsonPropertyName("gross_tonnage")]
        public int GrossTonnage { get; set; }

        [JsonPropertyName("deadweight")]
        public int Deadweight { get; set; }

        [JsonPropertyName("year_built")]
        public int YearBuilt { get; set; }

        [JsonPropertyName("engine_power")]
        public int EnginePower { get; set; }

        [JsonPropertyName("engine_type")]
        public string EngineType { get; set; } = string.Empty;
    }
}
