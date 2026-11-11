using SailNexus.Engines.Abstract;
using SailNexus.DTOs.Scrapers;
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

public partial class ScraperDataEngine
{


    private static readonly string[] KnownMakes = new[]
    {
        "Island Packet", "Pacific Seacraft", "Cabo Rico", "Hans Christian", "Bristol Channel",
        "Cape Dory", "Com-Pac", "Rob Roy", "S2", "C&C", "J Boats",
        "Catalina", "Hunter", "Beneteau", "Jeanneau", "Bavaria", "Hanse", "Dufour",
        "Pearson", "Tartan", "Sabre", "Morris", "Hinckley", "Hallberg-Rassy",
        "Oyster", "Swan", "Baltic", "Wauquiez", "Amel", "Lagoon", "Fountaine",
        "Leopard", "Privilege", "Catana", "Outremer", "Gunboat",
        "MacGregor", "Ranger", "Ericson", "Cal", "Columbia", "Irwin", "Morgan",
        "Whitby", "Westsail", "Alberg", "Bristol", "Shannon", "Valiant",
        "Endeavour", "Freedom", "Nonsuch", "Cabo", "Gulfstar", "Watkins",
        "O'Day", "Precision", "Seaward", "Compac", "Quickstep", "Dehler",
        "Moody", "Najad", "Malo", "Contest", "Victoire", "Feeling", "Etap",
        "X-Yachts", "Elan", "Salona", "AD Boats", "Arcona", "Southerly",
        "Westerly", "Sadler", "Contessa", "Rival", "Twister",
        "Bayliner", "Sea Ray", "Boston Whaler", "Grady-White", "Robalo",
        "Wellcraft", "Maxum", "Chaparral", "Regal", "Rinker"
    };

    private void TryExtractMakeModelFromTitle(ExtractedListingData data)
    {
        if (string.IsNullOrWhiteSpace(data.Title)) return;

        var title = data.Title.Trim();

        // Strip leading year (e.g., "1985 Catalina 30")
        var yearMatch = Regex.Match(title, @"^((?:19|20)\d{2})\s+(.+)$");
        if (yearMatch.Success)
        {
            title = yearMatch.Groups[2].Value.Trim();
            if (!data.Year.HasValue && int.TryParse(yearMatch.Groups[1].Value, out var year))
                data.Year = year;
        }

        // Try matching against known makes (longest match first)
        foreach (var make in KnownMakes)
        {
            if (title.StartsWith(make, StringComparison.OrdinalIgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(data.Make))
                    data.Make = make;

                var remainder = title[make.Length..].Trim();
                // Strip noise suffixes
                remainder = Regex.Replace(remainder, @"\s*[-–—]\s*(for sale|price reduced|reduced|must sell|motivated).*$", "", RegexOptions.IgnoreCase).Trim();

                if (!string.IsNullOrWhiteSpace(remainder) && string.IsNullOrWhiteSpace(data.Model))
                {
                    // Take first 1-3 tokens as model
                    var tokens = remainder.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                    data.Model = string.Join(" ", tokens.Take(Math.Min(3, tokens.Length)));
                }
                return;
            }
        }
    }

}
