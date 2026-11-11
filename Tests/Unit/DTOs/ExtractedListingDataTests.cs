using System.Text.Json;
using SailNexus.DTOs.Scrapers;
using Xunit;

namespace SailNexus.Tests.Unit.DTOsScrapers;

public class ExtractedListingDataTests
{
    private static readonly JsonSerializerOptions _options = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    [Fact]
    public void Deserializes_Full_WireShape_Without_Losing_Fields()
    {
        const string json = """
        {
          "title": "1976 Westsail 32 Ketch",
          "price": 65000,
          "make": "Westsail",
          "model": "32",
          "year": 1976,
          "length_overall": 32,
          "source_url": "https://marina.example/westsail-32",
          "source": "YachtWorld",
          "beam": 11.0,
          "draft": 5.0,
          "hull_material": "Fiberglass",
          "keel_type": "Full Keel",
          "engine_make": "Perkins",
          "engine_model": "4-108",
          "engine_horsepower": 50,
          "engine_year": 1976,
          "engine_hours": 1200,
          "engine_type": "Diesel",
          "fuel_type": "Diesel",
          "fuel_capacity": 80.0,
          "water_capacity": 140.0,
          "holding_tank_capacity": 20.0,
          "berths": 6,
          "heads": 1,
          "cabins": 2,
          "city": "Newport",
          "state": "RI",
          "country": "United States",
          "location": "Newport, RI",
          "condition": "Good",
          "equipment": ["Life raft", "Windlass"],
          "electronics": ["Chartplotter", "Radar", "AIS"],
          "safety_equipment": ["Life raft", "EPIRB"],
          "broker_name": "Yacht Brokers Inc",
          "broker_email": "broker@example.com",
          "broker_phone": "555-0123",
          "description": "Classic blue-water cruiser",
          "images": ["https://cdn/1.jpg", "https://cdn/2.jpg"],
          "main_image_url": "https://cdn/1.jpg"
        }
        """;

        var dto = JsonSerializer.Deserialize<ExtractedListingData>(json, _options);

        Assert.NotNull(dto);
        Assert.Equal("1976 Westsail 32 Ketch", dto!.Title);
        Assert.Equal(65000m, dto.Price);
        Assert.Equal("Westsail", dto.Make);
        Assert.Equal("32", dto.Model);
        Assert.Equal(1976, dto.Year);
        Assert.Equal(32m, dto.LengthOverall);
        Assert.Equal("https://marina.example/westsail-32", dto.SourceUrl);
        Assert.Equal("YachtWorld", dto.Source);
        Assert.Equal(11.0m, dto.Beam);
        Assert.Equal(5.0m, dto.Draft);
        Assert.Equal("Fiberglass", dto.HullMaterial);
        Assert.Equal("Full Keel", dto.KeelType);
        Assert.Equal("Perkins", dto.EngineMake);
        Assert.Equal("4-108", dto.EngineModel);
        Assert.Equal(50, dto.EngineHorsepower);
        Assert.Equal(1976, dto.EngineYear);
        Assert.Equal(1200, dto.EngineHours);
        Assert.Equal("Diesel", dto.EngineType);
        Assert.Equal("Diesel", dto.FuelType);
        Assert.Equal(80.0m, dto.FuelCapacity);
        Assert.Equal(140.0m, dto.WaterCapacity);
        Assert.Equal(20.0m, dto.HoldingTankCapacity);
        Assert.Equal(6, dto.Berths);
        Assert.Equal(1, dto.Heads);
        Assert.Equal(2, dto.Cabins);
        Assert.Equal("Newport", dto.City);
        Assert.Equal("RI", dto.State);
        Assert.Equal("United States", dto.Country);
        Assert.Equal("Newport, RI", dto.Location);
        Assert.Equal("Good", dto.Condition);
        Assert.NotNull(dto.Equipment);
        Assert.Contains("Life raft", dto.Equipment!);
        Assert.NotNull(dto.Electronics);
        Assert.NotNull(dto.SafetyEquipment);
        Assert.Equal("Yacht Brokers Inc", dto.BrokerName);
        Assert.Equal("broker@example.com", dto.BrokerEmail);
        Assert.Equal("Classic blue-water cruiser", dto.Description);
        Assert.NotNull(dto.Images);
        Assert.Equal(2, dto.Images!.Count);
        Assert.Equal("https://cdn/1.jpg", dto.MainImageUrl);
    }

    [Fact]
    public void Deserializes_Partial_Payload_Leaves_Missing_Fields_Null()
    {
        const string json = """
        {
          "title": "Minimal Listing",
          "price": 1000,
          "source_url": "https://x/1",
          "source": "X"
        }
        """;
        var dto = JsonSerializer.Deserialize<ExtractedListingData>(json, _options);

        Assert.NotNull(dto);
        Assert.Equal("Minimal Listing", dto!.Title);
        Assert.Equal(1000m, dto.Price);
        Assert.Null(dto.Make);
        Assert.Null(dto.Model);
        Assert.Null(dto.Year);
        Assert.Null(dto.LengthOverall);
        Assert.Null(dto.Equipment);
    }

    [Fact]
    public void HasMinimumRequiredData_True_When_Title_Set()
    {
        var dto = new ExtractedListingData { Title = "Something" };
        Assert.True(dto.HasMinimumRequiredData(), "A non-empty Title alone should satisfy minimum required data");
    }

    [Fact]
    public void HasMinimumRequiredData_False_When_All_Keys_Empty()
    {
        var dto = new ExtractedListingData
        {
            Title = "",
            Make = null,
            Model = "  ",
            Price = null,
        };
        Assert.False(dto.HasMinimumRequiredData(), "All key fields blank/null should fail the minimum-required-data check");
    }

    [Fact]
    public void GetEffectiveSourceUrl_Prefers_SourceUrl_Over_DetailUrl()
    {
        var dto = new ExtractedListingData
        {
            SourceUrl = "https://primary/",
            DetailUrl = "https://detail/",
        };
        Assert.Equal("https://primary/", dto.GetEffectiveSourceUrl());
    }

    [Fact]
    public void GetEffectiveSourceUrl_Falls_Back_To_DetailUrl_When_SourceUrl_Null()
    {
        var dto = new ExtractedListingData
        {
            SourceUrl = null,
            DetailUrl = "https://detail/",
        };
        Assert.Equal("https://detail/", dto.GetEffectiveSourceUrl());
    }

    [Fact]
    public void Clone_Deep_Copies_Images_List()
    {
        var original = new ExtractedListingData
        {
            Title = "t",
            Images = new List<string> { "a", "b" },
        };
        var clone = original.Clone();
        clone.Images!.Add("c");
        Assert.Equal(2, original.Images!.Count);
        Assert.Equal(3, clone.Images.Count);
    }

    [Fact]
    public void Serialize_RoundTrip_Preserves_Wire_Names()
    {
        var dto = new ExtractedListingData
        {
            Title = "T",
            LengthOverall = 41.5m,
            SourceUrl = "https://x/",
            Source = "X",
        };
        var json = JsonSerializer.Serialize(dto);
        Assert.Contains("\"length_overall\":41.5", json);
        Assert.Contains("\"source_url\"", json);
        Assert.DoesNotContain("\"LengthOverall\"", json);
    }
}
