using Microsoft.EntityFrameworkCore;
using SailNexus.Data;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Listings;
using System.Text.RegularExpressions;

namespace SailNexus.Services.DataQuality;

public partial class DataQualityService : IDataQualityService
{
    // ----- Quality scoring -----
    private const int InitialQualityScore = 100;
    private const int PassingQualityScore = 70;

    // ----- Penalties -----
    private const int PenaltyMissingTitle = 20;
    private const int PenaltyShortTitle = 10;
    private const int PenaltyInvalidPrice = 25;
    private const int PenaltyExcessivePrice = 5;
    private const int PenaltyMissingLocation = 15;
    private const int PenaltyMissingDescription = 15;
    private const int PenaltyShortDescription = 10;
    private const int PenaltyMissingMake = 10;
    private const int PenaltyMissingModel = 10;
    private const int PenaltyInvalidYear = 10;
    private const int PenaltyMissingYear = 5;
    private const int PenaltyInvalidLength = 10;
    private const int PenaltyMissingImages = 20;

    // ----- Validation thresholds -----
    private const int MinTitleLength = 10;
    private const int MinDescriptionLength = 50;
    private const decimal ExcessivePriceThreshold = 10_000_000m; // 10M USD looks suspicious
    private const int MinValidYear = 1800;
    private const int MaxYearFutureOffset = 2;

    // ----- Batch processing -----
    private const int FixBatchSize = 100;

    // ----- Issue status -----
    private const string IssueStatusCritical = "Critical";
    private const string IssueStatusOpen = "Open";
    private const string IssueTypeValidation = "Validation";

    // ----- Compiled regexes (single instance, reused per call) -----
    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex ExcessiveWhitespaceRegex();

    [GeneratedRegex(@"<[^>]+>")]
    private static partial Regex HtmlTagRegex();

    private readonly SailboatNexusContext _context;
    private readonly ILogger<DataQualityService> _logger;

    public DataQualityService(SailboatNexusContext context, ILogger<DataQualityService> logger)
    {
        _context = context;
        _logger = logger;
    }

    public Task<DataQualityReport> ValidateListingAsync(BoatListing listing)
    {
        var report = new DataQualityReport
        {
            ListingId = listing.Id,
            ListingTitle = listing.Title ?? "",
            Source = listing.Source ?? "",
            ValidationDate = DateTime.UtcNow,
            Issues = new List<string>(),
            Suggestions = new List<string>(),
            DetailedIssues = new List<DataQualityIssue>(),
            PassesValidation = true
        };

        var qualityScore = InitialQualityScore;

        // Title validation
        if (string.IsNullOrWhiteSpace(listing.Title))
        {
            report.Issues.Add("Title is required");
            report.Suggestions.Add("Add a descriptive title for the boat listing");
            qualityScore -= PenaltyMissingTitle;
        }
        else if (listing.Title.Length < MinTitleLength)
        {
            report.Issues.Add("Title is too short");
            report.Suggestions.Add($"Provide a more descriptive title (at least {MinTitleLength} characters)");
            qualityScore -= PenaltyShortTitle;
        }

        // Price validation
        if (listing.Price <= 0)
        {
            report.Issues.Add("Price must be greater than zero");
            report.Suggestions.Add("Set a valid price for the boat");
            qualityScore -= PenaltyInvalidPrice;
        }
        else if (listing.Price > ExcessivePriceThreshold)
        {
            report.Issues.Add("Price seems unusually high");
            report.Suggestions.Add("Verify the price is correct");
            qualityScore -= PenaltyExcessivePrice;
        }

        // Location validation
        if (string.IsNullOrWhiteSpace(listing.Location))
        {
            report.Issues.Add("Location is missing");
            report.Suggestions.Add("Add location information");
            qualityScore -= PenaltyMissingLocation;
        }

        // Description validation
        if (string.IsNullOrWhiteSpace(listing.Description))
        {
            report.Issues.Add("Description is missing");
            report.Suggestions.Add("Add a detailed description of the boat");
            qualityScore -= PenaltyMissingDescription;
        }
        else if (listing.Description.Length < MinDescriptionLength)
        {
            report.Issues.Add("Description is too brief");
            report.Suggestions.Add($"Provide a more detailed description (at least {MinDescriptionLength} characters)");
            qualityScore -= PenaltyShortDescription;
        }

        // Make and Model validation
        if (string.IsNullOrWhiteSpace(listing.Make))
        {
            report.Issues.Add("Make is missing");
            report.Suggestions.Add("Specify the boat manufacturer");
            qualityScore -= PenaltyMissingMake;
        }

        if (string.IsNullOrWhiteSpace(listing.Model))
        {
            report.Issues.Add("Model is missing");
            report.Suggestions.Add("Specify the boat model");
            qualityScore -= PenaltyMissingModel;
        }

        // Year validation
        if (listing.Year.HasValue)
        {
            var currentYear = DateTime.Now.Year;
            var maxYear = currentYear + MaxYearFutureOffset;
            if (listing.Year < MinValidYear || listing.Year > maxYear)
            {
                report.Issues.Add("Year seems invalid");
                report.Suggestions.Add($"Verify the year is between {MinValidYear} and {maxYear}");
                qualityScore -= PenaltyInvalidYear;
            }
        }
        else
        {
            report.Issues.Add("Year is missing");
            report.Suggestions.Add("Add the year the boat was built");
            qualityScore -= PenaltyMissingYear;
        }

        // Length validation
        if (listing.LengthOverall.HasValue && listing.LengthOverall <= 0)
        {
            report.Issues.Add("Length must be greater than zero");
            report.Suggestions.Add("Provide a valid boat length");
            qualityScore -= PenaltyInvalidLength;
        }

        // Image validation
        if (!listing.Images?.Any() == true)
        {
            report.Issues.Add("No images available");
            report.Suggestions.Add("Add photos of the boat to improve listing quality");
            qualityScore -= PenaltyMissingImages;
        }

        foreach (var issue in report.Issues)
        {
            var status = issue.Contains("required") || issue.Contains("missing")
                ? IssueStatusCritical
                : IssueStatusOpen;
            report.DetailedIssues.Add(new DataQualityIssue
            {
                IssueType = IssueTypeValidation,
                Description = issue,
                Status = status,
                ListingId = listing.Id,
                CreatedDate = DateTime.UtcNow
            });
        }

        report.QualityScore = Math.Max(0, qualityScore);
        report.PassesValidation = report.QualityScore >= PassingQualityScore;

        return Task.FromResult(report);
    }

    public async Task<List<DataQualityReport>> ValidateListingBatchAsync(List<BoatListing> listings)
    {
        var reports = new List<DataQualityReport>();

        foreach (var listing in listings)
        {
            var report = await ValidateListingAsync(listing);
            reports.Add(report);
        }

        return reports;
    }

    public async Task FixCommonQualityIssuesAsync()
    {
        var fixedCount = 0;

        _logger.LogInformation("Starting common quality issue fixes");

        var totalListings = await _context.BoatListings.CountAsync();
        var processed = 0;

        while (processed < totalListings)
        {
            var listings = await _context.BoatListings
                .OrderBy(l => l.Id)
                .Skip(processed)
                .Take(FixBatchSize)
                .ToListAsync();

            if (listings.Count == 0)
                break;

            foreach (var listing in listings)
            {
                var changed = false;

                // Fix 1: Trim whitespace from text fields
                if (listing.Title != null && listing.Title != listing.Title.Trim())
                {
                    listing.Title = listing.Title.Trim();
                    changed = true;
                }

                if (listing.Make != null && listing.Make != listing.Make.Trim())
                {
                    listing.Make = listing.Make.Trim();
                    changed = true;
                }

                if (listing.Model != null && listing.Model != listing.Model.Trim())
                {
                    listing.Model = listing.Model.Trim();
                    changed = true;
                }

                if (listing.City != null && listing.City != listing.City.Trim())
                {
                    listing.City = listing.City.Trim();
                    changed = true;
                }

                if (listing.State != null && listing.State != listing.State.Trim())
                {
                    listing.State = listing.State.Trim();
                    changed = true;
                }

                // Fix 2: Collapse excessive whitespace in title and description
                if (listing.Title != null)
                {
                    var collapsed = ExcessiveWhitespaceRegex().Replace(listing.Title, " ");
                    if (collapsed != listing.Title)
                    {
                        listing.Title = collapsed;
                        changed = true;
                    }
                }

                if (listing.Description != null)
                {
                    // Remove HTML tags from description
                    var stripped = HtmlTagRegex().Replace(listing.Description, " ");
                    // Collapse excessive whitespace
                    stripped = ExcessiveWhitespaceRegex().Replace(stripped, " ").Trim();
                    if (stripped != listing.Description)
                    {
                        listing.Description = stripped;
                        changed = true;
                    }
                }

                // Fix 3: Standardize invalid prices (negative prices set to 0)
                if (listing.Price < 0)
                {
                    listing.Price = 0;
                    changed = true;
                }

                // Fix 4: Fix invalid year values
                if (listing.Year.HasValue)
                {
                    var currentYear = DateTime.Now.Year;
                    var maxYear = currentYear + MaxYearFutureOffset;
                    if (listing.Year < MinValidYear || listing.Year > maxYear)
                    {
                        listing.Year = null;
                        changed = true;
                    }
                }

                // Fix 5: Fix invalid length values
                if (listing.LengthOverall.HasValue && listing.LengthOverall <= 0)
                {
                    listing.LengthOverall = null;
                    changed = true;
                }

                if (changed)
                    fixedCount++;
            }

            await _context.SaveChangesAsync();
            processed += listings.Count;
        }

        _logger.LogInformation("Fixed common quality issues in {FixedCount} listings out of {TotalCount} processed",
            fixedCount, totalListings);
    }
}
