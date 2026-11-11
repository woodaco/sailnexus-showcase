using SailNexus.DTOs.Scrapers;
using SailNexus.Engines.Abstract;
using SailNexus.Infrastructure;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using SailNexus.Services.Extraction;
using SailNexus.Utilities;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SailNexus.Engines.Concrete;

/// <summary>
/// PURE Engine for processing raw scraper data and extracting structured sailboat listings.
/// IDesign Pattern: Contains ONLY pure business logic - NO repositories, NO DbContext, NO external services.
/// All I/O operations have been moved to the managers (PythonScraperManager,
/// IScraperStatusCallbackService / IScraperSemanticCallbackService /
/// IScraperRunCancellationService / IScraperFixtureCallbackService).
/// </summary>
public partial class ScraperDataEngine : IScraperDataEngine
{
    private static readonly Dictionary<string, string> DomainToSourceName = new(StringComparer.OrdinalIgnoreCase)
    {
        { "yachtworld.com", "YachtWorld" },
        { "boattrader.com", "Boat Trader" },
        { "boats.com", "Boats.com" },
        { "sailboatlistings.com", "Sailboat Listings" },
        { "yachtbroker.com", "Yacht Broker" },
        { "sailboat-cruiser.com", "Sailboat Cruiser" },
        { "theyachtmarket.com", "The Yacht Market" },
        { "apolloduck.com", "Apollo Duck" },
        { "rightboat.com", "Rightboat" },
        { "boatsandoutboards.co.uk", "Boats And Outboards" },
        { "yachthub.com", "YachtHub" },
        { "boat24.com", "Boat24" },
        { "denison-yachting.com", "Denison Yachting" },
        { "worthavenueyachts.com", "Worth Avenue Yachts" },
        { "marinasearch.co", "Marina Search" },
        { "craigslist.org", "Craigslist" },
        { "facebook.com", "Facebook Marketplace" },
        { "marketplace.facebook.com", "Facebook Marketplace" },
        { "ebay.com", "eBay" },
        { "horizonyachtcharters.com", "Horizon Yacht Charters" },
        { "catamarans.com", "Catamarans.com" },
        { "multihullcentral.com", "Multihull Central" },
    };

    private readonly ILogger<ScraperDataEngine> _logger;

    public ScraperDataEngine(ILogger<ScraperDataEngine> logger)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

}
