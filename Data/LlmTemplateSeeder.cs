using SailNexus.Models.Enums;
using SailNexus.Models.LlmTemplates;
using System.Text.Json;

namespace SailNexus.Data;

public static class LlmTemplateSeeder
{
    public static async Task SeedAsync(SailboatNexusContext context)
    {
        if (!context.LlmGeneratedTemplates.Any(t => t.Domain == ScraperDomains.YachtWorld))
        {
            var yachtWorldTemplate = CreateYachtWorldTemplate();
            await context.LlmGeneratedTemplates.AddAsync(yachtWorldTemplate);
        }

        if (!context.LlmGeneratedTemplates.Any(t => t.Domain == ScraperDomains.BoatTrader))
        {
            var boatTraderTemplate = CreateBoatTraderTemplate();
            await context.LlmGeneratedTemplates.AddAsync(boatTraderTemplate);
        }

        if (!context.LlmGeneratedTemplates.Any(t => t.Domain == ScraperDomains.BoatsCom))
        {
            var boatsComTemplate = CreateBoatsComTemplate();
            await context.LlmGeneratedTemplates.AddAsync(boatsComTemplate);
        }

        if (!context.LlmGeneratedTemplates.Any(t => t.Domain == ScraperDomains.BoatListings))
        {
            var boatListingsTemplate = CreateBoatListingsTemplate();
            await context.LlmGeneratedTemplates.AddAsync(boatListingsTemplate);
        }

        await context.SaveChangesAsync();
    }

    private static LlmGeneratedTemplate CreateYachtWorldTemplate()
    {
        var templateData = new
        {
            Name = "YachtWorld.com - Production Template",
            ScraperType = "YachtWorld",
            Description = "Production-ready, optimized scraper for YachtWorld.com listings.",
            TargetUrl = "https://www.yachtworld.com/boats-for-sale/type-sail/",
            TargetDomain = ScraperDomains.YachtWorld,
            ExtractionConfig = new
            {
                Container = ".listings-container .listing-item",
                Fields = new Dictionary<string, object>
                {
                    { "title", new { Selector = ".listing-title", IsRequired = true, DataType = "text" } },
                    { "price", new { Selector = ".price", IsRequired = true, DataType = "price" } },
                    { "year", new { Selector = ".year", IsRequired = false, DataType = "number" } },
                    { "make", new { Selector = ".make", IsRequired = false, DataType = "text" } },
                    { "model", new { Selector = ".model", IsRequired = false, DataType = "text" } },
                    { "length", new { Selector = ".length", IsRequired = false, DataType = "dimension" } },
                    { "location", new { Selector = ".location", IsRequired = false, DataType = "text" } },
                    { "url", new { Selector = "a.listing-link", IsRequired = true, DataType = "url", Attribute = "href" } },
                    { "images", new { Selector = ".listing-gallery img", IsRequired = false, DataType = "url", Attribute = "src" } },
                    { "brokerName", new { Selector = ".broker-name", IsRequired = false, DataType = "text" } }
                }
            },
            Behavior = new
            {
                UseProxy = true,
                AntiDetectionLevel = 4,
                UseFlaresolverr = true,
                DelayMin = 5000,
                DelayMax = 15000
            },
            Metadata = new
            {
                ConfidenceScore = 0.98,
                Version = "1.0.0",
                LearningNotes = new List<string> { "⚠️ YachtWorld ToS prohibits scraping - API access recommended", "High-value professional brokerage data but legally restricted" }
            }
        };

        return new LlmGeneratedTemplate
        {
            WebsiteName = "YachtWorld.com",
            Domain = ScraperDomains.YachtWorld,
            TargetUrl = "https://www.yachtworld.com/boats-for-sale/type-sail/",
            Status = LlmTemplateStatus.ProductionReady,
            ConfidenceScore = 0.98m,
            GeneratedTemplateJson = JsonSerializer.Serialize(new
            {
                ExtractionConfig = templateData.ExtractionConfig,
                Behavior = templateData.Behavior,
                Metadata = templateData.Metadata
            }),
            LlmAnalysisJson = JsonSerializer.Serialize(new
            {
                Analysis = "Template analysis",
                Complexity = "Medium",
                RecommendedApproach = "CSS Selectors"
            }),
            GeneratedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsActive = true,
            GeneratedBy = "SystemSeeder"
        };
    }
    private static LlmGeneratedTemplate CreateBoatTraderTemplate()
    {
        var templateData = new
        {
            Name = "BoatTrader.com - Production Template",
            ScraperType = "BoatTrader",
            Description = "Production-ready, optimized scraper for BoatTrader.com listings.",
            TargetUrl = "https://www.boattrader.com/boats/type-sail/",
            TargetDomain = ScraperDomains.BoatTrader,
            ExtractionConfig = new
            {
                Container = ".boat-listings .listing-item",
                Fields = new Dictionary<string, object>
                {
                    { "title", new { Selector = ".listing-title", IsRequired = true, DataType = "text" } },
                    { "price", new { Selector = ".price", IsRequired = true, DataType = "price" } },
                    { "year", new { Selector = ".year", IsRequired = false, DataType = "number" } },
                    { "make", new { Selector = ".make", IsRequired = false, DataType = "text" } },
                    { "model", new { Selector = ".model", IsRequired = false, DataType = "text" } },
                    { "length", new { Selector = ".length", IsRequired = false, DataType = "dimension" } },
                    { "location", new { Selector = ".location", IsRequired = false, DataType = "text" } },
                    { "url", new { Selector = "a.listing-link", IsRequired = true, DataType = "url", Attribute = "href" } },
                    { "images", new { Selector = ".listing-gallery img", IsRequired = false, DataType = "url", Attribute = "src" } },
                    { "sellerType", new { Selector = ".seller-type", IsRequired = false, DataType = "text" } }
                }
            },
            Behavior = new
            {
                UseProxy = true,
                AntiDetectionLevel = 4,
                DelayMin = 4000,
                DelayMax = 12000
            },
            Metadata = new
            {
                ConfidenceScore = 0.97,
                Version = "1.0.0",
                LearningNotes = new List<string> { "⚠️ BoatTrader ToS prohibits scraping - API access recommended", "Mixed dealer/private seller inventory" }
            }
        };

        return new LlmGeneratedTemplate
        {
            WebsiteName = "BoatTrader.com",
            Domain = ScraperDomains.BoatTrader,
            TargetUrl = "https://www.boattrader.com/boats/type-sail/",
            Status = LlmTemplateStatus.ProductionReady,
            ConfidenceScore = 0.97m,
            GeneratedTemplateJson = JsonSerializer.Serialize(new
            {
                ExtractionConfig = templateData.ExtractionConfig,
                Behavior = templateData.Behavior,
                Metadata = templateData.Metadata
            }),
            LlmAnalysisJson = JsonSerializer.Serialize(new
            {
                Analysis = "Template analysis",
                Complexity = "Medium",
                RecommendedApproach = "CSS Selectors"
            }),
            GeneratedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsActive = true,
            GeneratedBy = "SystemSeeder"
        };
    }
    private static LlmGeneratedTemplate CreateBoatsComTemplate()
    {
        var templateData = new
        {
            Name = "Boats.com - Production Template",
            ScraperType = "Boats.com",
            Description = "Production-ready, optimized scraper for Boats.com listings.",
            TargetUrl = "https://www.boats.com/boats/type-sail/",
            TargetDomain = ScraperDomains.BoatsCom,
            ExtractionConfig = new
            {
                Container = ".boat-listings .listing-item",
                Fields = new Dictionary<string, object>
                {
                    { "title", new { Selector = ".listing-title", IsRequired = true, DataType = "text" } },
                    { "price", new { Selector = ".price", IsRequired = true, DataType = "price" } },
                    { "year", new { Selector = ".year", IsRequired = false, DataType = "number" } },
                    { "make", new { Selector = ".make", IsRequired = false, DataType = "text" } },
                    { "model", new { Selector = ".model", IsRequired = false, DataType = "text" } },
                    { "length", new { Selector = ".length", IsRequired = false, DataType = "dimension" } },
                    { "location", new { Selector = ".location", IsRequired = false, DataType = "text" } },
                    { "url", new { Selector = "a.listing-link", IsRequired = true, DataType = "url", Attribute = "href" } },
                    { "images", new { Selector = ".listing-gallery img", IsRequired = false, DataType = "url", Attribute = "src" } },
                    { "editorialContent", new { Selector = ".editorial-content", IsRequired = false, DataType = "text" } }
                }
            },
            Behavior = new
            {
                UseProxy = true,
                AntiDetectionLevel = 4,
                DelayMin = 3000,
                DelayMax = 10000
            },
            Metadata = new
            {
                ConfidenceScore = 0.96,
                Version = "1.0.0",
                LearningNotes = new List<string> { "⚠️ Boats.com ToS prohibits scraping - API access recommended", "Rich editorial content mixed with listings" }
            }
        };

        return new LlmGeneratedTemplate
        {
            WebsiteName = "Boats.com",
            Domain = ScraperDomains.BoatsCom,
            TargetUrl = "https://www.boats.com/boats/type-sail/",
            Status = LlmTemplateStatus.ProductionReady,
            ConfidenceScore = 0.96m,
            GeneratedTemplateJson = JsonSerializer.Serialize(new
            {
                ExtractionConfig = templateData.ExtractionConfig,
                Behavior = templateData.Behavior,
                Metadata = templateData.Metadata
            }),
            LlmAnalysisJson = JsonSerializer.Serialize(new
            {
                Analysis = "Template analysis",
                Complexity = "Medium",
                RecommendedApproach = "CSS Selectors"
            }),
            GeneratedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsActive = true,
            GeneratedBy = "SystemSeeder"
        };
    }
    private static LlmGeneratedTemplate CreateBoatListingsTemplate()
    {
        var templateData = new
        {
            Name = "BoatListings.com - Production Template",
            ScraperType = "BoatListings",
            Description = "Production-ready, optimized scraper for BoatListings.com listings.",
            TargetUrl = "https://www.boatlistings.com/",
            TargetDomain = ScraperDomains.BoatListings,
            ExtractionConfig = new
            {
                Container = ".tbl-pretty-photos .grid-item",
                Fields = new Dictionary<string, object>
                {
                    { "title", new { Selector = ".media-heading a", IsRequired = true, DataType = "text" } },
                    { "price", new { Selector = ".price", IsRequired = true, DataType = "price" } },
                    { "year", new { Selector = ".year", IsRequired = false, DataType = "number" } },
                    { "make", new { Selector = ".make", IsRequired = false, DataType = "text" } },
                    { "length", new { Selector = ".length", IsRequired = false, DataType = "dimension" } },
                    { "location", new { Selector = ".location", IsRequired = false, DataType = "text" } },
                    { "url", new { Selector = ".media-heading a", IsRequired = true, DataType = "url", Attribute = "href" } },
                    { "images", new { Selector = "img.img-responsive", IsRequired = false, DataType = "url", Attribute = "src" } }
                }
            },
            Behavior = new
            {
                AntiDetectionLevel = 2,
                DelayMin = 2000,
                DelayMax = 6000
            },
            Metadata = new
            {
                ConfidenceScore = 0.95,
                Version = "1.0.0",
                LearningNotes = new List<string> { "✅ Sailboat-focused FSBO platform - good for custom scraping", "Specialized in sailing vessels with detailed sailing specifications" }
            }
        };

        return new LlmGeneratedTemplate
        {
            WebsiteName = "BoatListings.com",
            Domain = ScraperDomains.BoatListings,
            TargetUrl = "https://www.boatlistings.com/",
            Status = LlmTemplateStatus.ProductionReady,
            ConfidenceScore = 0.95m,
            GeneratedTemplateJson = JsonSerializer.Serialize(new
            {
                ExtractionConfig = templateData.ExtractionConfig,
                Behavior = templateData.Behavior,
                Metadata = templateData.Metadata
            }),
            LlmAnalysisJson = JsonSerializer.Serialize(new
            {
                Analysis = "Template analysis",
                Complexity = "Medium",
                RecommendedApproach = "CSS Selectors"
            }),
            GeneratedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow,
            IsActive = true,
            GeneratedBy = "SystemSeeder"
        };
    }
}