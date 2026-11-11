using SailNexus.Services.Extraction;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

public class BoatFeatureListSerializerTests
{
    [Fact]
    public void Deserialize_CanonicalJsonArray_ReturnsList()
    {
        var raw = "[\"Windlass\", \"Bimini\"]";

        var result = BoatFeatureListSerializer.Deserialize(raw);

        Assert.NotNull(result);
        Assert.True(result!.Count == 2, $"canonical 2-element JSON array must yield 2 items; got {result.Count} ({string.Join(",", result)})");
        Assert.Equal(new[] { "Windlass", "Bimini" }, result);
    }

    [Fact]
    public void Deserialize_LegacyDescriptionObjects_ExtractsDescriptions()
    {
        // This is the exact buggy shape that's currently in the DB.
        var raw = "[{\"description\": \"9ft Highfield CL290 Hard Bottom Dinghy\"}, {\"description\": \"Tohatsu 9.8hp 4-Stroke outboard\"}]";

        var result = BoatFeatureListSerializer.Deserialize(raw);

        Assert.NotNull(result);
        Assert.True(result!.Count == 2, $"legacy [{{\"description\":...}}] objects must each become one string; got {result.Count}");
        Assert.Equal("9ft Highfield CL290 Hard Bottom Dinghy", result[0]);
        Assert.Equal("Tohatsu 9.8hp 4-Stroke outboard", result[1]);
    }

    [Fact]
    public void Deserialize_TypeAndDescriptionObjects_ExtractsDescription()
    {
        var raw = "[{\"type\": \"winch\", \"description\": \"Lewmar self-tailing\"}]";

        var result = BoatFeatureListSerializer.Deserialize(raw);

        // When both 'type' and 'description' keys are present, 'description'
        // is the human-readable feature label and must win over 'type'.
        Assert.NotNull(result);
        Assert.Single(result);
        Assert.True(
            result![0] == "Lewmar self-tailing",
            $"'description' must take precedence over 'type'; expected 'Lewmar self-tailing' but got '{result[0]}' (would surface raw type tokens to users)");
    }

    [Fact]
    public void Deserialize_ObjectsWithNameKey_UsesName()
    {
        var raw = "[{\"name\": \"GPS\"}, {\"name\": \"Radar\"}]";

        var result = BoatFeatureListSerializer.Deserialize(raw);

        Assert.NotNull(result);
        Assert.True(result!.Count == 2, $"two name-keyed objects must yield two items; got {result.Count}");
        Assert.Equal(new[] { "GPS", "Radar" }, result);
    }

    [Fact]
    public void Deserialize_CommaSeparatedCsv_Splits()
    {
        var raw = "radar, autopilot, gps, solar";

        var result = BoatFeatureListSerializer.Deserialize(raw);

        Assert.NotNull(result);
        Assert.True(result!.Count == 4, $"4-token CSV input must split into 4 trimmed items; got {result.Count}: [{string.Join("|", result)}]");
        Assert.Equal(new[] { "radar", "autopilot", "gps", "solar" }, result);
    }

    [Fact]
    public void Deserialize_MixedSeparators_Splits()
    {
        // Comma, semicolon, and newline must all be treated as item separators
        // so that legacy free-form description blobs deserialize cleanly.
        var raw = "radar; autopilot\ngps, solar";

        var result = BoatFeatureListSerializer.Deserialize(raw);

        Assert.NotNull(result);
        Assert.True(
            result!.Count == 4,
            $"comma+semicolon+newline must all act as separators; expected 4 items, got {result.Count}: [{string.Join("|", result)}]");
        Assert.Equal(new[] { "radar", "autopilot", "gps", "solar" }, result);
    }

    [Fact]
    public void Deserialize_SingleScalar_WrapsAsOneItemList()
    {
        var result = BoatFeatureListSerializer.Deserialize("radar only");

        Assert.NotNull(result);
        Assert.Single(result);
        Assert.True(
            result![0] == "radar only",
            $"single scalar must round-trip verbatim into [0]; got '{result[0]}'");
    }

    [Fact]
    public void Deserialize_Null_ReturnsNull()
    {
        // Null input must short-circuit to null (not throw, not [] ).
        Assert.Null(BoatFeatureListSerializer.Deserialize(null));
    }

    [Fact]
    public void Deserialize_Empty_ReturnsNull()
    {
        // Empty and whitespace-only inputs are indistinguishable from null:
        // both must collapse to null so callers don't persist empty lists.
        Assert.Null(BoatFeatureListSerializer.Deserialize(""));
        Assert.Null(BoatFeatureListSerializer.Deserialize("   "));
    }

    [Fact]
    public void Deserialize_EmptyJsonArray_ReturnsNull()
    {
        // A syntactically-valid but empty JSON array must normalize to null
        // so the column stays NULL rather than storing "[]".
        Assert.Null(BoatFeatureListSerializer.Deserialize("[]"));
    }

    [Fact]
    public void Deserialize_DedupesPreservingOrder()
    {
        var raw = "[\"radar\", \"gps\", \"radar\", \"vhf\"]";

        var result = BoatFeatureListSerializer.Deserialize(raw);

        // Duplicate "radar" must be removed; the first occurrence's index
        // determines final order (radar=0, gps=1, vhf=2).
        Assert.NotNull(result);
        Assert.True(
            result!.Count == 3,
            $"dedup must collapse the second 'radar' but keep gps and vhf; expected 3 items, got {result.Count}: [{string.Join("|", result)}]");
        Assert.Equal(new[] { "radar", "gps", "vhf" }, result);
    }

    [Fact]
    public void Serialize_NonEmptyList_ProducesJsonArray()
    {
        var list = new List<string> { "Windlass", "Bimini" };

        var result = BoatFeatureListSerializer.Serialize(list);

        // Canonical form is a compact JSON array with no whitespace —
        // anything else breaks the round-trip equality check below.
        Assert.Equal("[\"Windlass\",\"Bimini\"]", result);
    }

    [Fact]
    public void Serialize_Null_ReturnsNull()
    {
        // Null in → null out (the column stays NULL).
        Assert.Null(BoatFeatureListSerializer.Serialize(null));
    }

    [Fact]
    public void Serialize_EmptyList_ReturnsNull()
    {
        // Empty list must serialize to null, not "[]", so we never write
        // a meaningless empty-array string back to the DB.
        Assert.Null(BoatFeatureListSerializer.Serialize(new List<string>()));
    }

    [Fact]
    public void Roundtrip_CanonicalThenDeserialize_ReturnsOriginal()
    {
        var original = new List<string> { "Windlass", "Bimini", "Autopilot" };

        var json = BoatFeatureListSerializer.Serialize(original);
        var restored = BoatFeatureListSerializer.Deserialize(json);

        // Serialize → Deserialize must be lossless for already-clean lists.
        Assert.NotNull(restored);
        Assert.True(
            original.Count == restored!.Count,
            $"round-trip must preserve item count; serialized='{json}', restored.Count={restored.Count}, expected={original.Count}");
        Assert.Equal(original, restored);
    }

    [Fact]
    public void Deserialize_Idempotent_AfterLegacyRepair()
    {
        var legacy = "[{\"description\": \"Windlass\"}, {\"description\": \"Bimini\"}]";

        var first = BoatFeatureListSerializer.Deserialize(legacy);
        var reserialized = BoatFeatureListSerializer.Serialize(first);
        var second = BoatFeatureListSerializer.Deserialize(reserialized);

        // Deserializing the legacy shape, re-serializing it canonically, and
        // deserializing again must converge — otherwise the repair migration
        // would oscillate every time a row was touched.
        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.True(
            first!.Count == second!.Count,
            $"idempotent legacy repair must converge on item count; first={first.Count} ([{string.Join("|", first)}]), second={second.Count} ([{string.Join("|", second)}]), reserialized='{reserialized}'");
        Assert.Equal(first, second);
    }
}
