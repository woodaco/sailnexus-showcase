#nullable enable
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Enrichment;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Enrichment.Stages;

/// <summary>
/// Pure computation: derives displacement-length, sail-area-displacement,
/// capsize screening, comfort ratio, and hull speed from the resolved specs.
/// Writes the computed values onto a copy of the working boat in the context.
/// </summary>
public sealed class PerformanceRatioStage : IEnrichmentStage
{
    // Long ton in pounds (2240 lb).
    private const double PoundsPerLongTon = 2240.0;

    // Cubic feet per long ton of seawater (used for capsize screening: disp / 64 lb/ft^3 of seawater).
    private const double SeawaterDensityLbPerCubicFoot = 64.0;

    // Imperial-units conversion factor used in the SA/D ratio formula.
    private const double SailAreaDisplacementConversion = 35.0;

    // DLR formula uses (LWL/100)^3.
    private const double DisplacementLengthLwlDivisor = 100.0;

    // Comfort-ratio coefficient and LWL/LOA blend weights from Ted Brewer's formula.
    private const double ComfortRatioCoefficient = 0.65;
    private const double ComfortRatioLwlWeight = 0.7;
    private const double ComfortRatioLoaWeight = 0.3;
    private const double ComfortRatioBeamExponent = 1.33;

    // Hull-speed (knots) ≈ 1.34 * sqrt(LWL).
    private const double HullSpeedCoefficient = 1.34;

    private const int RatioRoundingDigits = 2;

    public EnrichmentStage Stage => EnrichmentStage.PerformanceRatios;

    public Task<StageOutcome> ExecuteAsync(EnrichmentContext ctx, CancellationToken ct)
    {
        if (ctx.ResolvedSpecs is not { } s)
        {
            return Task.FromResult<StageOutcome>(
                new StageOutcome.Fail("performance ratios require resolved specs", Retryable: false));
        }

        var missing = new List<string>();
        if (s.LengthWaterlineFt is null) missing.Add(nameof(s.LengthWaterlineFt));
        if (s.DisplacementLbs is null) missing.Add(nameof(s.DisplacementLbs));
        if (s.SailAreaSqFt is null) missing.Add(nameof(s.SailAreaSqFt));
        if (s.BeamFt is null) missing.Add(nameof(s.BeamFt));

        if (missing.Count > 0)
        {
            return Task.FromResult<StageOutcome>(
                new StageOutcome.Fail($"missing spec(s): {string.Join(", ", missing)}", Retryable: false));
        }

        var lwl = (double)s.LengthWaterlineFt!.Value;
        var disp = (double)s.DisplacementLbs!.Value;
        var sa = (double)s.SailAreaSqFt!.Value;
        var beam = (double)s.BeamFt!.Value;

        if (lwl <= 0 || disp <= 0 || sa <= 0 || beam <= 0)
        {
            return Task.FromResult<StageOutcome>(
                new StageOutcome.Fail("performance ratios require positive values", Retryable: false));
        }

        var dispLong = disp / PoundsPerLongTon;
        var dlRatio = dispLong / Math.Pow(lwl / DisplacementLengthLwlDivisor, 3);
        var saDispRatio = sa / Math.Pow(dispLong * SailAreaDisplacementConversion, 2.0 / 3.0);
        var capsize = beam / Math.Pow(disp / SeawaterDensityLbPerCubicFoot, 1.0 / 3.0);
        var loa = (double)(s.LengthOverallFt ?? s.LengthWaterlineFt!.Value);
        var comfort = disp / (ComfortRatioCoefficient
            * (ComfortRatioLwlWeight * lwl + ComfortRatioLoaWeight * loa)
            * Math.Pow(beam, ComfortRatioBeamExponent));
        var hullSpeedKts = HullSpeedCoefficient * Math.Sqrt(lwl);

        var updated = CopyBoat(ctx.WorkingBoat, s, dlRatio, saDispRatio, capsize, comfort, hullSpeedKts);
        return Task.FromResult<StageOutcome>(new StageOutcome.Continue(ctx.WithBoat(updated)));
    }

    private static Boat CopyBoat(Boat b, SailboatDataSpecs s,
        double dlRatio, double saDispRatio, double capsize, double comfort, double hullSpeedKts)
    {
        b.LengthOverall = s.LengthOverallFt ?? b.LengthOverall;
        b.LengthWaterline = s.LengthWaterlineFt ?? b.LengthWaterline;
        b.Beam = s.BeamFt ?? b.Beam;
        b.Draft = s.DraftFt ?? b.Draft;
        b.Displacement = s.DisplacementLbs ?? b.Displacement;
        b.Ballast = s.BallastLbs ?? b.Ballast;
        b.SailArea = s.SailAreaSqFt ?? b.SailArea;
        b.HullType = s.HullType ?? b.HullType;
        b.RigType = s.RigType ?? b.RigType;
        b.Designer = s.Designer ?? b.Designer;
        b.Builder = s.Builder ?? b.Builder;
        b.YearIntroduced = s.FirstYearBuilt ?? b.YearIntroduced;
        b.YearDiscontinued = s.LastYearBuilt ?? b.YearDiscontinued;
        b.DisplacementLengthRatio = (decimal)Math.Round(dlRatio, RatioRoundingDigits);
        b.SailAreaDisplacementRatio = (decimal)Math.Round(saDispRatio, RatioRoundingDigits);
        b.CapsizeScreeningFormula = (decimal)Math.Round(capsize, RatioRoundingDigits);
        b.ComfortRatio = (decimal)Math.Round(comfort, RatioRoundingDigits);
        b.HullSpeed = (decimal)Math.Round(hullSpeedKts, RatioRoundingDigits);
        return b;
    }
}
