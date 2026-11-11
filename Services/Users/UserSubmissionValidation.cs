using SailNexus.DTOs.Boats;

namespace SailNexus.Services.Users;

/// <summary>
/// Decimal-precision validation for user-submitted boat models.
/// Internal static helper used by the boat-model submission service —
/// pure function, no DI, no shared state (T-0688 Wave A/B/C convention:
/// validation helpers stay static, not interfaces).
/// Mirrors the precision/scale of the Boat entity's decimal columns
/// (see EF configuration in Data/SailboatNexusContext.cs).
/// </summary>
internal static class UserSubmissionValidation
{
    public static Dictionary<string, string[]> ValidateBoatModelDecimalPrecision(UserSubmittedBoatModelRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        // decimal(8,2) columns: max 999999.99
        void CheckDecimal8(string field, decimal? value)
        {
            if (value.HasValue && (value.Value < -999999.99m || value.Value > 999999.99m))
                errors[field] = [$"{field} must be between -999,999.99 and 999,999.99"];
        }

        // decimal(12,2) columns: max 9999999999.99
        void CheckDecimal12(string field, decimal? value)
        {
            if (value.HasValue && (value.Value < 0 || value.Value > 9999999999.99m))
                errors[field] = [$"{field} must be between 0 and 9,999,999,999.99"];
        }

        // decimal(5,2) columns: max 999.99
        void CheckDecimal5(string field, decimal? value)
        {
            if (value.HasValue && (value.Value < -999.99m || value.Value > 999.99m))
                errors[field] = [$"{field} must be between -999.99 and 999.99"];
        }

        // Dimensions: decimal(8,2)
        CheckDecimal8("LengthOverall", request.LengthOverall);
        CheckDecimal8("LengthWaterline", request.LengthWaterline);
        CheckDecimal8("Beam", request.Beam);
        CheckDecimal8("Draft", request.Draft);
        CheckDecimal8("DraftMinimum", request.DraftMinimum);
        CheckDecimal8("DraftMaximum", request.DraftMaximum);

        // Weight: decimal(12,2)
        CheckDecimal12("Displacement", request.Displacement);
        CheckDecimal12("Ballast", request.Ballast);

        // Sail areas: decimal(8,2)
        CheckDecimal8("SailAreaMain", request.SailAreaMain);
        CheckDecimal8("SailAreaJib", request.SailAreaJib);
        CheckDecimal8("SailAreaTotal", request.SailAreaTotal);
        CheckDecimal8("SailAreaSpinnaker", request.SailAreaSpinnaker);

        // MastHeight: decimal(5,2)
        CheckDecimal5("MastHeight", request.MastHeight);

        // Capacities: decimal(8,2)
        CheckDecimal8("FuelCapacity", request.FuelCapacity);
        CheckDecimal8("WaterCapacity", request.WaterCapacity);
        CheckDecimal8("HoldingTankCapacity", request.HoldingTankCapacity);

        // Speed: decimal(5,2)
        CheckDecimal5("MaxSpeed", request.MaxSpeed);
        CheckDecimal5("CruisingSpeed", request.CruisingSpeed);

        // Motor range: decimal(8,2)
        CheckDecimal8("MotorRange", request.MotorRange);

        // PHRF: decimal(5,2)
        CheckDecimal5("PHRFRating", request.PHRFRating);

        return errors;
    }
}
