using FluentAssertions;
using SailNexus.DTOs.Boats;
using SailNexus.DTOs.Common;
using SailNexus.Services.Search;
using Xunit;

namespace SailNexus.Tests.Unit.Services;

/// <summary>
/// Covers the core rule of FilterMerger: user-explicit values always win on conflict,
/// LLM-extracted values fill in only what the user didn't specify. Also covers the
/// excluded-fields escape hatch used by the interpretation chip ×-remove button.
///
/// The merger is rule-table driven (see <see cref="FilterMerger.Rules"/>); each rule
/// gets at minimum positive-merge / user-wins / excluded-skip coverage below.
/// </summary>
public class FilterMergerTests
{
    [Fact]
    public void Merge_NullLlmFilters_ReturnsUserFiltersClone()
    {
        var user = new BoatListingSearchRequest
        {
            MaxPrice = 150000,
            Makes = new List<string> { "Catalina" }
        };

        var result = FilterMerger.Merge(user, null);

        result.MaxPrice.Should().Be(150000,
            "with no LLM input the merger must passthrough every user scalar untouched");
        result.Makes.Should().Contain("Catalina",
            "user-supplied list values must survive a null-LLM merge");
        result.Should().NotBeSameAs(user,
            "FilterMerger must clone — callers mutating the result must not mutate the caller's request object");
    }

    [Fact]
    public void Merge_LlmFillsInUnspecifiedFields()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            MaxPrice = 200000,
            MinYear = 1990,
            MaxYear = 2010,
            Makes = new List<string> { "Catalina", "Hunter" }
        };

        var result = FilterMerger.Merge(user, llm);

        result.MaxPrice.Should().Be(200000m,
            "MaxPrice was unset on user, so the LLM extraction must populate it");
        result.MinYear.Should().Be(1990,
            "MinYear was unset on user, so the LLM extraction must populate it");
        result.MaxYear.Should().Be(2010,
            "MaxYear was unset on user, so the LLM extraction must populate it");
        result.Makes.Should().NotBeNull("LLM-extracted makes must populate empty user makes")
            .And.Contain(new[] { "Catalina", "Hunter" },
                "every LLM-suggested make must appear in the merged makes list");
    }

    [Fact]
    public void Merge_LocationsPrimaryFlattensToState()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Locations = new List<LocationFilter>
            {
                new() { Type = "state", Value = "Florida", Priority = "primary" }
            }
        };

        var result = FilterMerger.Merge(user, llm);

        result.State.Should().Be("Florida",
            "a LocationFilter with Type=state must flatten into the request's State scalar");
    }

    [Fact]
    public void Merge_FeaturesBecomeSimpleList()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Features = new List<FeatureFilter>
            {
                new() { Feature = "solar panels", Importance = "required" },
                new() { Feature = "liveaboard", Importance = "preferred" }
            }
        };

        var result = FilterMerger.Merge(user, llm);

        result.Features.Should().NotBeNull(
            "FeatureFilter list must flatten into the request's plain string list, not null")
            .And.HaveCount(2,
                "both LLM-extracted features must survive the FeatureFilter -> string flatten")
            .And.Contain(new[] { "solar panels", "liveaboard" },
                "the Feature.Feature property is the canonical label and must be preserved verbatim");
    }

    [Fact]
    public void Merge_EmptyExtractedListsDoNotOverwriteUser()
    {
        var user = new BoatListingSearchRequest { Makes = new List<string> { "Beneteau" } };
        var llm = new ExtractedSearchFilters { Makes = new List<string>() };

        var result = FilterMerger.Merge(user, llm);

        result.Makes.Should().ContainSingle(
            "an empty LLM list is not a signal — it must NOT clobber the user's explicit pick")
            .Which.Should().Be("Beneteau",
                "the user's explicit Makes selection must be preserved exactly");
    }

    [Fact]
    public void RulePaths_ContainsAllExpectedFieldKeys()
    {
        // Sentinels: if any of these stop appearing in RulePaths the frontend chip-remove
        // contract is broken — those keys are also what the UI sends back in
        // excludedExtractedFields.
        var paths = FilterMerger.RulePaths;

        paths.Should().Contain(
            new[]
            {
                "MinPrice", "MaxPrice",
                "MinLength", "MaxLength",
                "MinYear", "MaxYear",
                "Makes", "HullMaterials", "RigTypes", "KeelTypes",
                "Condition", "Features", "Locations",
            },
            "RulePaths is the source of truth for chip-remove keys — dropping any of these silently breaks the UI's excludedExtractedFields contract with the backend");
    }

    // -------------------------------------------------------------------------
    // Per-rule coverage. Each rule gets: positive merge, user-wins, excluded-skip.
    // -------------------------------------------------------------------------

    public static IEnumerable<object[]> ScalarRuleCases() => new List<object[]>
    {
        new object[]
        {
            "MinPrice",
            (Action<BoatListingSearchRequest>)(u => u.MinPrice = 50000m),
            (Action<ExtractedSearchFilters>)(l => l.MinPrice = 75000m),
            (Func<BoatListingSearchRequest, object?>)(r => r.MinPrice),
            (object)50000m, (object)75000m,
        },
        new object[]
        {
            "MaxPrice",
            (Action<BoatListingSearchRequest>)(u => u.MaxPrice = 150000m),
            (Action<ExtractedSearchFilters>)(l => l.MaxPrice = 200000m),
            (Func<BoatListingSearchRequest, object?>)(r => r.MaxPrice),
            (object)150000m, (object)200000m,
        },
        new object[]
        {
            "MinLength",
            (Action<BoatListingSearchRequest>)(u => u.MinLength = 30m),
            (Action<ExtractedSearchFilters>)(l => l.MinLength = 35m),
            (Func<BoatListingSearchRequest, object?>)(r => r.MinLength),
            (object)30m, (object)35m,
        },
        new object[]
        {
            "MaxLength",
            (Action<BoatListingSearchRequest>)(u => u.MaxLength = 50m),
            (Action<ExtractedSearchFilters>)(l => l.MaxLength = 60m),
            (Func<BoatListingSearchRequest, object?>)(r => r.MaxLength),
            (object)50m, (object)60m,
        },
        new object[]
        {
            "MinYear",
            (Action<BoatListingSearchRequest>)(u => u.MinYear = 2000),
            (Action<ExtractedSearchFilters>)(l => l.MinYear = 1990),
            (Func<BoatListingSearchRequest, object?>)(r => r.MinYear),
            (object)2000, (object)1990,
        },
        new object[]
        {
            "MaxYear",
            (Action<BoatListingSearchRequest>)(u => u.MaxYear = 2015),
            (Action<ExtractedSearchFilters>)(l => l.MaxYear = 2020),
            (Func<BoatListingSearchRequest, object?>)(r => r.MaxYear),
            (object)2015, (object)2020,
        },
    };

    [Theory]
    [MemberData(nameof(ScalarRuleCases))]
    public void Rule_Scalar_PositiveMerge(
        string path,
        Action<BoatListingSearchRequest> setUser,
        Action<ExtractedSearchFilters> setLlm,
        Func<BoatListingSearchRequest, object?> read,
        object userValue,
        object llmValue)
    {
        _ = setUser; _ = userValue;
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters();
        setLlm(llm);

        var result = FilterMerger.Merge(user, llm);

        read(result).Should().Be(llmValue,
            "rule '{0}': user left the field unset, so the LLM-extracted value must populate it", path);
    }

    [Theory]
    [MemberData(nameof(ScalarRuleCases))]
    public void Rule_Scalar_UserWins(
        string path,
        Action<BoatListingSearchRequest> setUser,
        Action<ExtractedSearchFilters> setLlm,
        Func<BoatListingSearchRequest, object?> read,
        object userValue,
        object llmValue)
    {
        _ = llmValue;
        var user = new BoatListingSearchRequest();
        setUser(user);
        var llm = new ExtractedSearchFilters();
        setLlm(llm);

        var result = FilterMerger.Merge(user, llm);

        read(result).Should().Be(userValue,
            "rule '{0}': on conflict the user-explicit value must always win over the LLM extraction", path);
    }

    [Theory]
    [MemberData(nameof(ScalarRuleCases))]
    public void Rule_Scalar_ExcludedSkip(
        string path,
        Action<BoatListingSearchRequest> setUser,
        Action<ExtractedSearchFilters> setLlm,
        Func<BoatListingSearchRequest, object?> read,
        object userValue,
        object llmValue)
    {
        _ = setUser; _ = userValue; _ = llmValue;
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters();
        setLlm(llm);

        var result = FilterMerger.Merge(user, llm, new[] { path });

        read(result).Should().BeNull(
            "rule '{0}' was in the excludedExtractedFields list, so the merger must skip it entirely and leave the field null",
            path);
    }

    // ---- List-shaped rules (Makes, HullMaterials, RigTypes, KeelTypes) ----

    public static IEnumerable<object[]> StringListRuleCases() => new List<object[]>
    {
        new object[]
        {
            "Makes",
            (Func<BoatListingSearchRequest, List<string>?>)(r => r.Makes),
            (Action<BoatListingSearchRequest, List<string>>)((r, v) => r.Makes = v),
            (Action<ExtractedSearchFilters, List<string>>)((l, v) => l.Makes = v),
        },
        new object[]
        {
            "HullMaterials",
            (Func<BoatListingSearchRequest, List<string>?>)(r => r.HullMaterials),
            (Action<BoatListingSearchRequest, List<string>>)((r, v) => r.HullMaterials = v),
            (Action<ExtractedSearchFilters, List<string>>)((l, v) => l.HullMaterials = v),
        },
        new object[]
        {
            "RigTypes",
            (Func<BoatListingSearchRequest, List<string>?>)(r => r.RigTypes),
            (Action<BoatListingSearchRequest, List<string>>)((r, v) => r.RigTypes = v),
            (Action<ExtractedSearchFilters, List<string>>)((l, v) => l.RigTypes = v),
        },
        new object[]
        {
            "KeelTypes",
            (Func<BoatListingSearchRequest, List<string>?>)(r => r.KeelTypes),
            (Action<BoatListingSearchRequest, List<string>>)((r, v) => r.KeelTypes = v),
            (Action<ExtractedSearchFilters, List<string>>)((l, v) => l.KeelTypes = v),
        },
    };

    [Theory]
    [MemberData(nameof(StringListRuleCases))]
    public void Rule_StringList_PositiveMerge(
        string path,
        Func<BoatListingSearchRequest, List<string>?> read,
        Action<BoatListingSearchRequest, List<string>> setUser,
        Action<ExtractedSearchFilters, List<string>> setLlm)
    {
        _ = setUser;
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters();
        setLlm(llm, new List<string> { "alpha", "beta" });

        var result = FilterMerger.Merge(user, llm);

        var actual = read(result);
        actual.Should().NotBeNull("list-rule '{0}': LLM list must populate the unset user field", path)
            .And.Equal(new[] { "alpha", "beta" },
                "list-rule '{0}': order and contents of the LLM list must be preserved exactly", path);
    }

    [Theory]
    [MemberData(nameof(StringListRuleCases))]
    public void Rule_StringList_UserWins(
        string path,
        Func<BoatListingSearchRequest, List<string>?> read,
        Action<BoatListingSearchRequest, List<string>> setUser,
        Action<ExtractedSearchFilters, List<string>> setLlm)
    {
        var user = new BoatListingSearchRequest();
        setUser(user, new List<string> { "user-pick" });
        var llm = new ExtractedSearchFilters();
        setLlm(llm, new List<string> { "llm-pick" });

        var result = FilterMerger.Merge(user, llm);

        read(result).Should().Equal(new[] { "user-pick" },
            "list-rule '{0}': user list takes precedence — LLM 'llm-pick' must NOT be merged in or appended", path);
    }

    [Theory]
    [MemberData(nameof(StringListRuleCases))]
    public void Rule_StringList_ExcludedSkip(
        string path,
        Func<BoatListingSearchRequest, List<string>?> read,
        Action<BoatListingSearchRequest, List<string>> setUser,
        Action<ExtractedSearchFilters, List<string>> setLlm)
    {
        _ = setUser;
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters();
        setLlm(llm, new List<string> { "alpha" });

        var result = FilterMerger.Merge(user, llm, new[] { path });

        var actual = read(result) ?? new List<string>();
        actual.Should().BeEmpty(
            "list-rule '{0}': field was in excludedExtractedFields, so the rule must be skipped — neither null-coalesced empty list nor [\"alpha\"] is acceptable",
            path);
    }

    // ---- Condition (LLM key is singular, request field is plural) ----

    [Fact]
    public void Rule_Condition_PositiveMerge()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters { Condition = new List<string> { "Excellent", "Good" } };

        var result = FilterMerger.Merge(user, llm);

        result.Conditions.Should().NotBeNull(
            "the singular LLM key 'Condition' must flatten into the plural request field 'Conditions'")
            .And.Contain(new[] { "Excellent", "Good" },
                "every value in the LLM Condition list must be present in the merged Conditions list");
    }

    [Fact]
    public void Rule_Condition_UserWins()
    {
        var user = new BoatListingSearchRequest { Conditions = new List<string> { "New" } };
        var llm = new ExtractedSearchFilters { Condition = new List<string> { "Excellent" } };

        var result = FilterMerger.Merge(user, llm);

        result.Conditions.Should().ContainSingle(
            "user explicitly set Conditions=[New]; the LLM 'Excellent' must NOT be appended or override")
            .Which.Should().Be("New",
                "the user's literal value must be preserved verbatim when the rule resolves user-wins");
    }

    [Fact]
    public void Rule_Condition_ExcludedSkip()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters { Condition = new List<string> { "Excellent" } };

        var result = FilterMerger.Merge(user, llm, new[] { "Condition" });

        (result.Conditions ?? new List<string>()).Should().BeEmpty(
            "Condition was in excludedExtractedFields — the LLM-extracted 'Excellent' must not surface in the merged Conditions");
    }

    // ---- Features (LLM emits FeatureFilter, request stores plain strings) ----

    [Fact]
    public void Rule_Features_PositiveMerge()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Features = new List<FeatureFilter> { new() { Feature = "watermaker" } }
        };

        var result = FilterMerger.Merge(user, llm);

        result.Features.Should().NotBeNull(
            "FeatureFilter -> string flatten must populate empty user features, not leave it null")
            .And.Contain("watermaker",
                "FeatureFilter.Feature is the canonical label and must round-trip into the merged Features list verbatim");
    }

    [Fact]
    public void Rule_Features_UserWins()
    {
        var user = new BoatListingSearchRequest { Features = new List<string> { "radar" } };
        var llm = new ExtractedSearchFilters
        {
            Features = new List<FeatureFilter> { new() { Feature = "watermaker" } }
        };

        var result = FilterMerger.Merge(user, llm);

        result.Features.Should().ContainSingle(
            "user-set Features=[radar] must win — LLM 'watermaker' must not be appended or merged")
            .Which.Should().Be("radar",
                "user's explicit feature label must be preserved verbatim under user-wins");
    }

    [Fact]
    public void Rule_Features_ExcludedSkip()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Features = new List<FeatureFilter> { new() { Feature = "watermaker" } }
        };

        var result = FilterMerger.Merge(user, llm, new[] { "Features" });

        (result.Features ?? new List<string>()).Should().BeEmpty(
            "Features was in excludedExtractedFields — the LLM 'watermaker' must be skipped, not flattened in");
    }

    // ---- Locations (flatten by Type) ----

    [Fact]
    public void Rule_Locations_PositiveMerge_FlattensCity()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Locations = new List<LocationFilter>
            {
                new() { Type = "city", Value = "Annapolis" }
            }
        };

        var result = FilterMerger.Merge(user, llm);

        result.City.Should().Be("Annapolis",
            "a LocationFilter with Type=city must populate request.City, not State or Country");
    }

    [Fact]
    public void Rule_Locations_PositiveMerge_FlattensCountry()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Locations = new List<LocationFilter>
            {
                new() { Type = "country", Value = "Croatia" }
            }
        };

        var result = FilterMerger.Merge(user, llm);

        result.Country.Should().Be("Croatia",
            "a LocationFilter with Type=country must populate request.Country, not State or City");
    }

    [Fact]
    public void Rule_Locations_PositiveMerge_FlattensFreeformToLocation()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Locations = new List<LocationFilter>
            {
                new() { Type = "region", Value = "Pacific Northwest" }
            }
        };

        var result = FilterMerger.Merge(user, llm);

        result.State.Should().Be("Pacific Northwest",
            "freeform location types (e.g. 'region') without a dedicated request scalar must fall through to State as the catch-all");
    }

    [Fact]
    public void Rule_Locations_UserWins_AnyLocationScalarBlocks()
    {
        var user = new BoatListingSearchRequest { State = "California" };
        var llm = new ExtractedSearchFilters
        {
            Locations = new List<LocationFilter>
            {
                new() { Type = "state", Value = "Florida" }
            }
        };

        var result = FilterMerger.Merge(user, llm);

        result.State.Should().Be("California",
            "user-set State must win even when the LLM extracted a different state value");
        result.City.Should().BeNull(
            "any user-set location scalar (State here) must block the entire LLM Locations rule — it must not fall through to populate City");
        result.Country.Should().BeNull(
            "any user-set location scalar (State here) must block the entire LLM Locations rule — it must not fall through to populate Country");
    }

    [Fact]
    public void Rule_Locations_ExcludedSkip()
    {
        var user = new BoatListingSearchRequest();
        var llm = new ExtractedSearchFilters
        {
            Locations = new List<LocationFilter>
            {
                new() { Type = "state", Value = "Florida" }
            }
        };

        var result = FilterMerger.Merge(user, llm, new[] { "Locations" });

        result.State.Should().BeNull(
            "Locations rule was in excludedExtractedFields — Type=state must NOT flatten into request.State");
        result.City.Should().BeNull(
            "Locations rule was excluded — no LocationFilter Type may flatten into any sibling scalar");
        result.Country.Should().BeNull(
            "Locations rule was excluded — no LocationFilter Type may flatten into any sibling scalar");
    }
}
