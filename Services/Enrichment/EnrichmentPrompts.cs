#nullable enable
using System.Text;
using SailNexus.DTOs.Enrichment;
using SailNexus.Models.Listings;

namespace SailNexus.Services.Enrichment;

/// <summary>Centralised LLM prompt construction for the enrichment pipeline.
/// Keeping prompts in one place makes them easy to audit and version.</summary>
internal static class EnrichmentPrompts
{
    public static string BoatDescription(Boat boat, SailboatDataSpecs specs)
    {
        var sb = new StringBuilder(1024);
        sb.AppendLine("You are writing an encyclopaedic description of a sailboat model.");
        sb.AppendLine("Output 2-3 sentences, factual, no marketing copy, no superlatives.");
        sb.AppendLine("Focus on hull form, rig type, designer intent, and typical use case.");
        sb.AppendLine();
        sb.AppendLine("Boat:");
        sb.Append("  Make: ").AppendLine(boat.Make);
        sb.Append("  Model: ").AppendLine(boat.Model);
        if (boat.YearIntroduced is { } year) sb.Append("  Year Introduced: ").AppendLine(year.ToString());
        if (specs.LengthOverallFt is { } loa) sb.Append("  LOA: ").Append(loa).AppendLine(" ft");
        if (specs.BeamFt is { } beam) sb.Append("  Beam: ").Append(beam).AppendLine(" ft");
        if (specs.DisplacementLbs is { } disp) sb.Append("  Displacement: ").Append(disp).AppendLine(" lbs");
        if (!string.IsNullOrWhiteSpace(specs.HullType)) sb.Append("  Hull: ").AppendLine(specs.HullType);
        if (!string.IsNullOrWhiteSpace(specs.RigType)) sb.Append("  Rig: ").AppendLine(specs.RigType);
        if (!string.IsNullOrWhiteSpace(specs.Designer)) sb.Append("  Designer: ").AppendLine(specs.Designer);
        if (!string.IsNullOrWhiteSpace(specs.Builder)) sb.Append("  Builder: ").AppendLine(specs.Builder);
        return sb.ToString();
    }
}
