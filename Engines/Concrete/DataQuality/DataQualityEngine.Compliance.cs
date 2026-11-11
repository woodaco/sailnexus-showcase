using SailNexus.DTOs.Analytics;
using SailNexus.Models.DataQuality;
using SailNexus.Models.Enums;
using SailNexus.Models.Listings;
using System.Text.Json;
using DtoDataQualityIssue = SailNexus.DTOs.Analytics.DataQualityIssue;

namespace SailNexus.Engines.Concrete;

public partial class DataQualityEngine
{

    public ComplianceResult CheckComplianceStandards(BoatListing listing)
    {
        try
        {
            var result = new ComplianceResult();
            var checks = new List<ComplianceCheck>();

            // Data completeness compliance
            checks.Add(new ComplianceCheck
            {
                CheckName = "Data Completeness",
                Standard = "BOAT_DATA_STANDARD",
                Passed = !string.IsNullOrWhiteSpace(listing.Title) && listing.Price > 0,
                Description = "Required fields must be present",
                RequiredAction = "Fill in missing required fields",
                Severity = nameof(DataQualityAlertSeverity.High)
            });

            result.Checks = checks;
            result.IsCompliant = checks.All(c => c.Passed);
            result.ComplianceScore = (checks.Count(c => c.Passed) / (double)checks.Count) * FullScore;

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking compliance standards for listing {ListingId}", listing.Id);
            throw;
        }
    }

    /// <summary>
    /// Generate improvement suggestions for a listing.
    /// Pure business logic - no I/O.
    /// </summary>
    public QualityImprovementSuggestions GenerateImprovementSuggestions(BoatListing listing)
    {
        try
        {
            var suggestions = new QualityImprovementSuggestions();
            var improvementSuggestions = new List<ImprovementSuggestion>();

            // Generate suggestions based on missing or poor quality fields
            if (string.IsNullOrWhiteSpace(listing.Title))
            {
                improvementSuggestions.Add(new ImprovementSuggestion
                {
                    SuggestionId = "ADD_TITLE",
                    Title = "Add descriptive title",
                    Description = "A clear, descriptive title improves listing visibility and quality",
                    Category = "Content",
                    Priority = "High",
                    Impact = ImpactMissingTitle,
                    EffortLevel = 1,
                    Steps = new List<string> { "Create a title that includes boat make, model, and year" }
                });
            }

            if (listing.Images == null || listing.Images.Count == 0)
            {
                improvementSuggestions.Add(new ImprovementSuggestion
                {
                    SuggestionId = "ADD_IMAGES",
                    Title = "Add high-quality images",
                    Description = "Images significantly improve listing appeal and quality score",
                    Category = "Media",
                    Priority = "High",
                    Impact = ImpactAddImages,
                    EffortLevel = 2,
                    Steps = new List<string> { "Take exterior photos", "Take interior photos", "Add detail shots" }
                });
            }

            suggestions.Suggestions = improvementSuggestions;
            suggestions.PotentialScoreImprovement = improvementSuggestions.Sum(s => s.Impact);

            return suggestions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating improvement suggestions for listing {ListingId}", listing.Id);
            throw;
        }
    }

    // Helper methods for quality assessment

    /// <summary>
    /// Calculates a similarity score between two boat listings using weighted attribute matching.
    /// </summary>
    private double CalculateSimilarityScore(BoatListing source, BoatListing candidate)
    {
        double score = 0.0;

        // Make matching: +0.3 for exact match
        if (!string.IsNullOrEmpty(source.Make) && !string.IsNullOrEmpty(candidate.Make))
        {
            if (source.Make.Equals(candidate.Make, StringComparison.OrdinalIgnoreCase))
            {
                score += SimMakeExact;
            }
            else if (source.Make.Contains(candidate.Make, StringComparison.OrdinalIgnoreCase) ||
                     candidate.Make.Contains(source.Make, StringComparison.OrdinalIgnoreCase))
            {
                score += SimMakePartial;
            }
        }

        // Model matching: exact or partial
        if (!string.IsNullOrEmpty(source.Model) && !string.IsNullOrEmpty(candidate.Model))
        {
            if (source.Model.Equals(candidate.Model, StringComparison.OrdinalIgnoreCase))
            {
                score += SimModelExact;
            }
            else if (source.Model.Contains(candidate.Model, StringComparison.OrdinalIgnoreCase) ||
                     candidate.Model.Contains(source.Model, StringComparison.OrdinalIgnoreCase))
            {
                score += SimModelPartial;
            }
        }

        // Year matching: scales linearly within max-diff window
        if (source.Year.HasValue && candidate.Year.HasValue)
        {
            var yearDiff = Math.Abs(source.Year.Value - candidate.Year.Value);
            if (yearDiff <= SimYearMaxDiff)
            {
                var yearScore = SimYearMaxScore * (1.0 - (yearDiff / (double)SimYearMaxDiff));
                score += yearScore;
            }
        }

        // Price matching: scales linearly within max-diff percentage
        if (source.Price > 0 && candidate.Price > 0)
        {
            var priceDiff = Math.Abs(source.Price - candidate.Price) / source.Price;
            if (priceDiff <= SimPriceMaxDiffPct)
            {
                var priceScore = SimPriceMaxScore * (1.0 - (double)(priceDiff / SimPriceMaxDiffPct));
                score += priceScore;
            }
        }

        // Location matching: +0.1 for same region
        var sourceLocation = GetNormalizedLocation(source);
        var candidateLocation = GetNormalizedLocation(candidate);

        if (!string.IsNullOrEmpty(sourceLocation) && !string.IsNullOrEmpty(candidateLocation))
        {
            if (sourceLocation.Equals(candidateLocation, StringComparison.OrdinalIgnoreCase))
            {
                score += SimLocationFull;
            }
            else
            {
                var sourceParts = sourceLocation.Split(',').Select(p => p.Trim()).ToList();
                var candidateParts = candidateLocation.Split(',').Select(p => p.Trim()).ToList();

                if (sourceParts.Any(sp => candidateParts.Any(cp =>
                    sp.Equals(cp, StringComparison.OrdinalIgnoreCase))))
                {
                    score += SimLocationPartial;
                }
            }
        }

        // Bonus: Length matching within max-diff window
        if (source.LengthOverall.HasValue && source.LengthOverall > 0 &&
            candidate.LengthOverall.HasValue && candidate.LengthOverall > 0)
        {
            var lengthDiff = Math.Abs(source.LengthOverall.Value - candidate.LengthOverall.Value);
            if (lengthDiff <= SimLengthMaxDiff)
            {
                var lengthScore = SimLengthMaxScore * (1.0 - (double)(lengthDiff / SimLengthMaxDiff));
                score += lengthScore;
            }
        }

        // Bonus: Same boat type
        if (!string.IsNullOrEmpty(source.BoatType) && !string.IsNullOrEmpty(candidate.BoatType))
        {
            if (source.BoatType.Equals(candidate.BoatType, StringComparison.OrdinalIgnoreCase))
            {
                score += SimBoatTypeBonus;
            }
        }

        // Bonus: Same hull material
        if (!string.IsNullOrEmpty(source.HullMaterial) && !string.IsNullOrEmpty(candidate.HullMaterial))
        {
            if (source.HullMaterial.Equals(candidate.HullMaterial, StringComparison.OrdinalIgnoreCase))
            {
                score += SimHullMaterialBonus;
            }
        }

        // Bonus: Same rig type
        if (!string.IsNullOrEmpty(source.RigType) && !string.IsNullOrEmpty(candidate.RigType))
        {
            if (source.RigType.Equals(candidate.RigType, StringComparison.OrdinalIgnoreCase))
            {
                score += SimRigTypeBonus;
            }
        }

        return Math.Min(1.0, score); // Cap at 1.0
    }

    private static string GetNormalizedLocation(BoatListing listing)
    {
        var parts = new List<string>();

        if (!string.IsNullOrEmpty(listing.City))
            parts.Add(listing.City);
        if (!string.IsNullOrEmpty(listing.State))
            parts.Add(listing.State);
        if (!string.IsNullOrEmpty(listing.Country))
            parts.Add(listing.Country);

        return string.Join(", ", parts);
    }

    private double CalculateCompletenessScore(BoatListing listing)
    {
        var totalWeight = 0.0;
        var achievedWeight = 0.0;

        var fields = new Dictionary<string, (object? value, double weight)>
        {
            { "Title", (listing.Title, _fieldWeights["Title"]) },
            { "Price", (listing.Price, _fieldWeights["Price"]) },
            { "Year", (listing.Year, _fieldWeights["Year"]) },
            { "Make", (listing.Make, _fieldWeights["Make"]) },
            { "Model", (listing.Model, _fieldWeights["Model"]) },
            { "Length", (listing.LengthOverall, _fieldWeights["Length"]) },
            { "Images", (listing.Images, _fieldWeights["Images"]) },
            { "Description", (listing.Description, _fieldWeights["Description"]) },
            { "Location", ((!string.IsNullOrWhiteSpace(listing.City) || !string.IsNullOrWhiteSpace(listing.State)) ? (object?)listing.City ?? listing.State : null, _fieldWeights["Location"]) },
            { "Contact", (listing.BrokerName ?? listing.BrokerEmail ?? listing.BrokerPhone, _fieldWeights["Contact"]) }
        };

        foreach (var (field, (value, weight)) in fields)
        {
            totalWeight += weight;

            if (IsFieldComplete(value))
            {
                achievedWeight += weight;
            }
        }

        return totalWeight > 0 ? (achievedWeight / totalWeight) * FullScore : 0;
    }

    private double CalculateAccuracyScore(BoatListing listing)
    {
        var accuracyFactors = new List<double>();

        if (listing.Price > 0)
        {
            var priceAccuracy = listing.Price > MinReasonablePrice && listing.Price < MaxReasonablePrice ? FullScore : HalfScore;
            accuracyFactors.Add(priceAccuracy);
        }

        if (listing.Year.HasValue)
        {
            var currentYear = DateTime.UtcNow.Year;
            var yearAccuracy = listing.Year >= MinValidYear && listing.Year <= currentYear + FutureYearAllowance ? FullScore : 0.0;
            accuracyFactors.Add(yearAccuracy);
        }

        return accuracyFactors.Count > 0 ? accuracyFactors.Average() : DefaultAccuracyScore;
    }

    private double CalculateConsistencyScore(BoatListing listing)
    {
        var consistencyFactors = new List<double>();

        if (!string.IsNullOrEmpty(listing.Title) && !string.IsNullOrEmpty(listing.Make))
        {
            var titleConsistency = listing.Title.ToLower().Contains(listing.Make.ToLower()) ? FullScore : HalfScore;
            consistencyFactors.Add(titleConsistency);
        }

        return consistencyFactors.Count > 0 ? consistencyFactors.Average() : DefaultConsistencyScore;
    }

    private double CalculateTimelinessScore(BoatListing listing)
    {
        var referenceDate = listing.LastUpdatedDate > DateTime.MinValue ? listing.LastUpdatedDate : listing.FirstSeenDate;
        var daysSinceUpdated = (DateTime.UtcNow - referenceDate).TotalDays;
        return Math.Max(0, FullScore - (daysSinceUpdated * TimelinessDecayPerDay));
    }

    private double CalculateReliabilityScore(BoatListing listing)
    {
        var reliabilityFactors = new List<double>();

        if (!string.IsNullOrEmpty(listing.BrokerName) || !string.IsNullOrEmpty(listing.BrokerEmail) || !string.IsNullOrEmpty(listing.BrokerPhone))
        {
            reliabilityFactors.Add(FullScore);
        }
        else
        {
            reliabilityFactors.Add(HalfScore);
        }

        if (listing.Images != null && listing.Images.Count > 0)
        {
            reliabilityFactors.Add(FullScore);
        }
        else
        {
            reliabilityFactors.Add(PartialReliabilityScore);
        }

        return reliabilityFactors.Count > 0 ? reliabilityFactors.Average() : DefaultReliabilityScore;
    }

    private bool IsFieldComplete(object? value)
    {
        return value switch
        {
            null => false,
            string str => !string.IsNullOrWhiteSpace(str),
            System.Collections.ICollection collection => collection.Count > 0,
            decimal dec => dec > 0,
            int i => i > 0,
            double d => d > 0,
            float f => f > 0,
            _ => true
        };
    }

    private string DetermineQualityGrade(double score)
    {
        return score switch
        {
            >= GradeAThreshold => "A",
            >= GradeBThreshold => "B",
            >= GradeCThreshold => "C",
            >= GradeDThreshold => "D",
            _ => "F"
        };
    }

    private void ValidateTitle(string? title, List<ValidationIssue> issues, Dictionary<string, bool> fieldValidation, Dictionary<string, string> validationDetails)
    {
        var isValid = !string.IsNullOrWhiteSpace(title) && title.Length >= MinTitleLength;
        fieldValidation["Title"] = isValid;

        if (!isValid)
        {
            issues.Add(new ValidationIssue
            {
                FieldName = "Title",
                IssueType = "Missing or Too Short",
                Description = "Title is missing or too short (minimum 10 characters)",
                Severity = nameof(DataQualityAlertSeverity.Critical),
                RecommendedAction = "Provide a descriptive title with at least 10 characters"
            });
        }

        validationDetails["Title"] = isValid ? "Valid" : "Invalid - too short or missing";
    }

    private void ValidatePrice(decimal? price, List<ValidationIssue> issues, Dictionary<string, bool> fieldValidation, Dictionary<string, string> validationDetails)
    {
        var isValid = price.HasValue && price > 0;
        fieldValidation["Price"] = isValid;

        if (!isValid)
        {
            issues.Add(new ValidationIssue
            {
                FieldName = "Price",
                IssueType = "Missing or Invalid",
                Description = "Price is missing or invalid",
                Severity = nameof(DataQualityAlertSeverity.Critical),
                RecommendedAction = "Provide a valid price greater than 0"
            });
        }

        validationDetails["Price"] = isValid ? "Valid" : "Invalid - missing or zero";
    }

    private void ValidateYear(int? year, List<ValidationIssue> issues, Dictionary<string, bool> fieldValidation, Dictionary<string, string> validationDetails)
    {
        var currentYear = DateTime.UtcNow.Year;
        var isValid = year.HasValue && year >= MinValidYear && year <= currentYear + FutureYearAllowance;
        fieldValidation["Year"] = isValid;

        if (!isValid)
        {
            issues.Add(new ValidationIssue
            {
                FieldName = "Year",
                IssueType = "Invalid Range",
                Description = "Year is outside valid range (1800 to current year + 2)",
                Severity = nameof(DataQualityAlertSeverity.Medium),
                RecommendedAction = "Provide a valid year within reasonable range"
            });
        }

        validationDetails["Year"] = isValid ? "Valid" : "Invalid - outside reasonable range";
    }

    private double CalculateValidationScore(Dictionary<string, bool> fieldValidation, List<ValidationIssue> issues)
    {
        var totalFields = fieldValidation.Count;
        var validFields = fieldValidation.Count(f => f.Value);
        var criticalIssues = issues.Count(i => i.Severity == DataQualityAlertSeverity.Critical.ToString());

        var baseScore = totalFields > 0 ? (validFields / (double)totalFields) * FullScore : 0;
        var penalty = criticalIssues * CriticalIssuePenalty;

        return Math.Max(0, baseScore - penalty);
    }
}
