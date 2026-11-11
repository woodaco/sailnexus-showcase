using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SailNexus.Models.Extractions.Templates;

namespace SailNexus.Data;

/// <summary>
/// Seeds the day-1 extraction templates for the Phase 2 refactor.
///
/// Every value in this file was extracted verbatim from the deleted Python
/// files so the scraper produces identical output when it switches from the
/// hardcoded pipeline to the DB-driven pipeline:
///
/// - Prompt text (standard boat listing) came from
///  <c>scraper_service/extraction/prompt_builder.py:206-284</c>.
/// - Sailboatdata prompt came from
///  <c>scraper_service/services/sailboatdata_llm_extractor.py:504-550</c>.
/// - URL ranking prompt came from
///  <c>scraper_service/extraction/prompt_builder.py:289-368</c>.
/// - Enum mappings came from
///  <c>scraper_service/extraction/field_normalizer.py:44-149</c>
///  (ENGINE_TYPE_MAP, CONDITION_MAP, HULL_MATERIAL_MAP, HULL_CONFIG_MAP,
///  KEEL_TYPE_MAP, RIG_TYPE_MAP).
/// - Cleaning rules came from
///  <c>scraper_service/extraction/prompt_builder.py:66-128</c>
///  (clean_content_for_extraction function).
/// - Field list came from the prompt template's FIELD DEFINITIONS section
///  at <c>prompt_builder.py:215-269</c>.
///
/// This seeder is idempotent upsert — it uses <c>Name</c>/<c>Key</c>/<c>FieldName</c>
/// as natural keys. New rows INSERT; existing rows UPDATE only the mutable
/// columns sourced from this file (so editing a prompt const here takes
/// effect on the next service boot). For <c>FieldSchemas</c>, rows no longer
/// present in the code manifest (orphans) are DELETED so removed fields
/// don't linger in the DB feeding stale instructions into the rendered
/// <c>{{field_list}}</c>.
/// </summary>
public static class ExtractionTemplatesSeeder
{
    public static async Task SeedAsync(SailboatNexusContext context, ILogger logger)
    {
        var added = 0;
        added += await SeedContentTypesAsync(context);
        added += await SeedTruncationPolicyAsync(context);
        added += await SeedEnumMappingGroupsAsync(context);

        // Order matters: prompt templates reference content types; extraction
        // templates reference prompts, truncation policies, and (indirectly)
        // field schemas; site profiles reference extraction templates.
        await context.SaveChangesAsync();  // Flush content types so FKs resolve

        added += await SeedPromptTemplatesAsync(context);
        await context.SaveChangesAsync();

        added += await SeedExtractionTemplatesAsync(context);
        await context.SaveChangesAsync();

        added += await SeedFieldSchemasAsync(context);
        added += await SeedCleaningRulesAsync(context);
        added += await SeedSiteProfilesAsync(context);

        await context.SaveChangesAsync();

        if (added > 0)
        {
            logger.LogInformation(
                "ExtractionTemplatesSeeder: seeded {Added} new rows across content types, " +
                "truncation policies, prompt templates, extraction templates, field schemas, " +
                "enum mappings, cleaning rules, and site profiles.",
                added);
        }
    }

    // ── ContentType ───────────────────────────────────────────────────

    private static async Task<int> SeedContentTypesAsync(SailboatNexusContext context)
    {
        var rows = new[]
        {
            new ContentType
            {
                Name = "boat_listing",
                Description = "General boat listing from marketplace sites (yachtworld, boats.com, boattrader, etc.).",
            },
            new ContentType
            {
                Name = "sailboat_specs",
                Description = "Manufacturer sailboat specification pages (sailboatdata.com and similar).",
            },
            new ContentType
            {
                Name = "url_ranking",
                Description = "URL ranking / classification for the crawl frontier.",
            },
        };

        // Upsert by Name. Keeps the class doc's "idempotent upsert" contract
        // — editing Description here takes effect on next boot.
        var existingByName = await context.ContentTypes.ToDictionaryAsync(c => c.Name);
        var changed = 0;
        foreach (var row in rows)
        {
            if (!existingByName.TryGetValue(row.Name, out var current))
            {
                context.ContentTypes.Add(row);
                changed++;
                continue;
            }
            if (current.Description != row.Description)
            {
                current.Description = row.Description;
                changed++;
            }
        }
        return changed;
    }

    // ── TruncationPolicy ──────────────────────────────────────────────

    private static async Task<int> SeedTruncationPolicyAsync(SailboatNexusContext context)
    {
        var desired = new TruncationPolicy
        {
            Name = "boat_listing_default",
            Description = "Default truncation strategy for boat listings: preserve 80% beginning, 20% ending. " +
                          "Ending is preserved because price and specs usually appear at the bottom of listing pages.",
            PreserveBeginning = true,
            PreserveEnding = true,
            BeginningRatio = 0.8m,
            EndingRatio = 0.2m,
            SafetyMarginTokens = 256,
            TruncationMarker = "\n\n[Content truncated due to length...]\n\n",
        };

        // Upsert by Name. Previous INSERT-only implementation silently
        // no-oped edits to these constants on re-run (the same bug that
        // was fixed for PromptTemplates). Mirror that upsert shape here
        // so changes to the policy params propagate on service restart.
        var existing = await context.TruncationPolicies.FirstOrDefaultAsync(p => p.Name == desired.Name);
        if (existing is null)
        {
            context.TruncationPolicies.Add(desired);
            return 1;
        }
        if (existing.Description != desired.Description
            || existing.PreserveBeginning != desired.PreserveBeginning
            || existing.PreserveEnding != desired.PreserveEnding
            || existing.BeginningRatio != desired.BeginningRatio
            || existing.EndingRatio != desired.EndingRatio
            || existing.SafetyMarginTokens != desired.SafetyMarginTokens
            || existing.TruncationMarker != desired.TruncationMarker)
        {
            existing.Description = desired.Description;
            existing.PreserveBeginning = desired.PreserveBeginning;
            existing.PreserveEnding = desired.PreserveEnding;
            existing.BeginningRatio = desired.BeginningRatio;
            existing.EndingRatio = desired.EndingRatio;
            existing.SafetyMarginTokens = desired.SafetyMarginTokens;
            existing.TruncationMarker = desired.TruncationMarker;
            return 1;
        }
        return 0;
    }

    // ── EnumMappingGroup + EnumMapping ────────────────────────────────
    // Verbatim copies of the six hardcoded Python dicts in
    // scraper_service/extraction/field_normalizer.py:44-149.

    private static readonly (string group, string canonicalJson, (string raw, string canonical)[] mappings)[] EnumGroups =
    {
        (
            "engine_type",
            "[\"Diesel\",\"Gasoline\",\"Electric\",\"Outboard\",\"Inboard\",\"Hybrid\",\"Sail Only\",\"Inboard/Outboard\",\"Saildrive\"]",
            new (string, string)[]
            {
                ("diesel", "Diesel"),
                ("gas", "Gasoline"),
                ("gasoline", "Gasoline"),
                ("petrol", "Gasoline"),
                ("gas/petrol", "Gasoline"),
                ("electric", "Electric"),
                ("outboard", "Outboard"),
                ("inboard", "Inboard"),
                ("hybrid", "Hybrid"),
                ("sail only", "Sail Only"),
                ("inboard/outboard", "Inboard/Outboard"),
                ("saildrive", "Saildrive"),
                ("none", "Sail Only"),
            }
        ),
        (
            "condition",
            "[\"Excellent\",\"Good\",\"Fair\",\"Poor\",\"New\"]",
            new (string, string)[]
            {
                ("excellent", "Excellent"),
                ("very good", "Good"),
                ("good", "Good"),
                ("fair", "Fair"),
                ("poor", "Poor"),
                ("new", "New"),
                ("like new", "Excellent"),
                ("project", "Poor"),
                ("needs work", "Poor"),
                ("bristol", "Excellent"),
                ("above average", "Good"),
                ("below average", "Fair"),
                ("average", "Fair"),
            }
        ),
        (
            "hull_material",
            "[\"Fiberglass\",\"Wood\",\"Steel\",\"Aluminum\",\"Carbon Fiber\",\"Composite\",\"Ferro-cement\"]",
            new (string, string)[]
            {
                ("fiberglass", "Fiberglass"),
                ("fibreglass", "Fiberglass"),
                ("grp", "Fiberglass"),
                ("frp", "Fiberglass"),
                ("fg", "Fiberglass"),
                ("glass", "Fiberglass"),
                ("wood", "Wood"),
                ("wooden", "Wood"),
                ("steel", "Steel"),
                ("aluminum", "Aluminum"),
                ("aluminium", "Aluminum"),
                ("carbon fiber", "Carbon Fiber"),
                ("carbon fibre", "Carbon Fiber"),
                ("composite", "Composite"),
                ("ferro cement", "Ferro-cement"),
                ("ferro-cement", "Ferro-cement"),
                ("ferrocement", "Ferro-cement"),
            }
        ),
        (
            "hull_configuration",
            "[\"Monohull\",\"Catamaran\",\"Trimaran\",\"Multihull\"]",
            new (string, string)[]
            {
                ("monohull", "Monohull"),
                ("catamaran", "Catamaran"),
                ("trimaran", "Trimaran"),
                ("multihull", "Multihull"),
            }
        ),
        (
            "keel_type",
            "[\"Fin Keel\",\"Full Keel\",\"Wing Keel\",\"Bulb Keel\",\"Bilge Keel\",\"Centerboard\",\"Swing Keel\",\"Lifting Keel\",\"Daggerboard\",\"Shoal Draft\"]",
            new (string, string)[]
            {
                ("fin keel", "Fin Keel"),
                ("fin", "Fin Keel"),
                ("full keel", "Full Keel"),
                ("full", "Full Keel"),
                ("long keel", "Full Keel"),
                ("wing keel", "Wing Keel"),
                ("wing", "Wing Keel"),
                ("bulb keel", "Bulb Keel"),
                ("bulb", "Bulb Keel"),
                ("bilge keel", "Bilge Keel"),
                ("bilge", "Bilge Keel"),
                ("twin keel", "Bilge Keel"),
                ("centerboard", "Centerboard"),
                ("centre board", "Centerboard"),
                ("swing keel", "Swing Keel"),
                ("lifting keel", "Lifting Keel"),
                ("daggerboard", "Daggerboard"),
                ("dagger board", "Daggerboard"),
                ("shoal draft", "Shoal Draft"),
                ("shoal", "Shoal Draft"),
            }
        ),
        (
            "rig_type",
            "[\"Sloop\",\"Cutter\",\"Ketch\",\"Yawl\",\"Schooner\",\"Gaff\",\"Cat\"]",
            new (string, string)[]
            {
                ("sloop", "Sloop"),
                ("fractional sloop", "Sloop"),
                ("masthead sloop", "Sloop"),
                ("cutter", "Cutter"),
                ("staysail cutter", "Cutter"),
                ("ketch", "Ketch"),
                ("masthead ketch", "Ketch"),
                ("staysail ketch", "Ketch"),
                ("yawl", "Yawl"),
                ("masthead yawl", "Yawl"),
                ("schooner", "Schooner"),
                ("gaff", "Gaff"),
                ("gaff rig", "Gaff"),
                ("gaff cutter", "Gaff"),
                ("cat", "Cat"),
                ("cat rig", "Cat"),
                ("cat boat", "Cat"),
            }
        ),
    };

    private static async Task<int> SeedEnumMappingGroupsAsync(SailboatNexusContext context)
    {
        var added = 0;
        foreach (var (groupName, canonicalJson, mappings) in EnumGroups)
        {
            var group = await context.EnumMappingGroups
                .Include(g => g.Mappings)
                .FirstOrDefaultAsync(g => g.Name == groupName);

            if (group == null)
            {
                group = new EnumMappingGroup
                {
                    Name = groupName,
                    Description = $"Canonical value normalization for the '{groupName}' field, " +
                                  "seeded from the deleted field_normalizer.py constants.",
                    CanonicalValuesJson = canonicalJson,
                };
                context.EnumMappingGroups.Add(group);
                // Flush so we can reference the new group's Id in child rows
                // on the same SaveChangesAsync.
                await context.SaveChangesAsync();
                added++;
            }

            var existingRaws = new HashSet<string>(
                group.Mappings.Select(m => m.RawValue.ToLowerInvariant()));

            foreach (var (raw, canonical) in mappings)
            {
                if (existingRaws.Contains(raw.ToLowerInvariant()))
                {
                    continue;
                }
                context.EnumMappings.Add(new EnumMapping
                {
                    GroupId = group.Id,
                    RawValue = raw,
                    CanonicalValue = canonical,
                    Confidence = 1.0m,
                });
                added++;
            }
        }
        return added;
    }

    // ── PromptTemplate ────────────────────────────────────────────────
    // Prompt text was extracted verbatim from the deleted Python files.
    // The templates use {{content}}, {{url}}, {{learned_rules}},
    // {{field_list}} placeholders that the Python PromptAssembler renders.

    private const string BoatListingSystemPrompt =
        "You are a data extraction assistant specializing in structured information extraction from web pages. " +
        "You MUST respond with ONLY valid JSON matching the requested schema. " +
        "No markdown, no explanations, no code blocks. Just the raw JSON.";

    private const string BoatListingUserPromptTemplate =
        """
        You are extracting structured data from a boat listing webpage. Return ONLY valid JSON.

        CRITICAL JSON FORMATTING RULES:
        - String values are SINGLE LINE by default - NO real newlines inside strings
        - EXCEPTION: the description field preserves paragraph breaks as the literal
          two-character escape \n\n (backslash + n + backslash + n) inside the JSON
          string. Do NOT put real newlines in that string either — the escape sequence
          travels across the wire and is expanded by the UI.
        - Use proper JSON escaping: \" for quotes inside strings
        - NO trailing commas after the last item in objects or arrays
        - Numbers must be raw numbers (not strings): 125000 not "125000"

        FIELD DEFINITIONS (use exactly these field names):
        {{field_list}}

        PARSING RULES:
        1. For title "1971 Ranger 29": make="Ranger", model="29", year=1971
        2. For price "$125,000": price=125000 (NUMBER, no commas or symbols)
        3. For "Length: 29' 6\"": length_overall=29.5
        4. For "LOA: 9.14m": length_overall=30.0 (convert meters to feet: multiply by 3.281)
        5. Convert liters to gallons: multiply by 0.264
        6. Use null for any field not found - do NOT make up data

        OUTPUT FORMAT:
        Return ONLY a JSON object (no markdown, no explanation):
        {{schema_text}}
        {{learned_rules}}

        SOURCE URL: {{url}}

        WEBPAGE CONTENT TO EXTRACT FROM:
        {{content}}
        """;

    private const string SailboatSpecsSystemPrompt =
        "You are a data extraction assistant specializing in sailboat manufacturer specifications. " +
        "You MUST respond with ONLY valid JSON. No markdown, no explanations.";

    private const string SailboatSpecsUserPromptTemplate =
        """
        You are extracting structured manufacturer specifications from a sailboat
        model page (e.g., sailboatdata.com). Return ONLY valid JSON.

        CRITICAL JSON FORMATTING RULES:
        - String values are SINGLE LINE by default - NO real newlines inside strings
        - EXCEPTION: the notes field preserves paragraph breaks as the literal
          two-character escape \n\n (backslash + n + backslash + n) inside the JSON
          string. Do NOT put real newlines in that string either — the escape
          sequence travels across the wire and is expanded by the UI.
        - Use proper JSON escaping: \" for quotes inside strings
        - NO trailing commas after the last item in objects or arrays
        - Numbers must be raw numbers (not strings): 19.83 not "19.83"

        FIELD DEFINITIONS (use exactly these field names):
        {{field_list}}

        PARSING RULES:
        1. For a combined title like "CATALINA 22": make="Catalina", model="22".
           Always split brand from model — never put both in one field.
        2. Convert metric values to imperial when the canonical field is imperial:
           meters → feet (multiply by 3.281), kilograms → pounds (multiply by 2.205),
           sq m → sq ft (multiply by 10.764).
        3. For a draft range like "3.5 / 5.0 ft", set draft=5.0 and draft_min=3.5.
        4. For aux power like "Recommended 5 - 7 HP": engine_power=5 (low end),
           engine_type="Outboard" (or whatever the page states).
        5. The notes field preserves the editorial paragraph verbatim — do not
           summarize or rewrite. Strip only line-break whitespace, not punctuation.
        6. Use null for any field not found - do NOT make up data.

        OUTPUT FORMAT:
        Return ONLY a JSON object (no markdown, no explanation):
        {{schema_text}}
        {{learned_rules}}

        SOURCE URL: {{url}}

        WEBPAGE CONTENT TO EXTRACT FROM:
        {{content}}
        """;

    private const string UrlRankingSystemPrompt =
        "You are an expert web-crawl URL classifier. For each URL you receive, " +
        "decide which category best fits its likely content and assign a relevance " +
        "score from 0.0 to 1.0 for finding the target content type. Output JSON only — " +
        "the response format is constrained by a JSON schema, any deviation will " +
        "be rejected.";

    private const string UrlRankingUserPromptTemplate =
        """
        Classify and score the following URLs. For each URL, return a JSON object
        with `url_index` (1..N, matching the numbered list below), `category`
        (one of: listing, index, category, pagination, detail, unrelated), and
        `score` (0.0 to 1.0, how likely this URL contains the target content).

        DOMAIN CONTEXT: {{domain_context}}

        URLS TO CLASSIFY:
        {{url_list}}

        Return a JSON object with a "rankings" array.
        """;

    private static async Task<int> SeedPromptTemplatesAsync(SailboatNexusContext context)
    {
        var boatListingType = await context.ContentTypes.FirstAsync(c => c.Name == "boat_listing");
        var sailboatSpecsType = await context.ContentTypes.FirstAsync(c => c.Name == "sailboat_specs");
        var urlRankingType = await context.ContentTypes.FirstAsync(c => c.Name == "url_ranking");

        var templates = new[]
        {
            new PromptTemplate
            {
                Name = "boat_listing_v1",
                Description = "Standard boat listing extraction prompt. Seeded from the deleted " +
                              "extraction/prompt_builder.py:206-284 hardcoded template.",
                ContentTypeId = boatListingType.Id,
                SystemPrompt = BoatListingSystemPrompt,
                UserPromptTemplate = BoatListingUserPromptTemplate,
                IsActive = true,
            },
            new PromptTemplate
            {
                Name = "sailboat_specs_v1",
                Description = "Sailboatdata.com specification page extraction prompt. Seeded from " +
                              "the deleted services/sailboatdata_llm_extractor.py:504-550 template.",
                ContentTypeId = sailboatSpecsType.Id,
                SystemPrompt = SailboatSpecsSystemPrompt,
                UserPromptTemplate = SailboatSpecsUserPromptTemplate,
                IsActive = true,
            },
            new PromptTemplate
            {
                Name = "url_ranking_v1",
                Description = "URL classification prompt for the tier-2 crawl-frontier scorer. " +
                              "Seeded from the deleted extraction/prompt_builder.py:289-368 template.",
                ContentTypeId = urlRankingType.Id,
                SystemPrompt = UrlRankingSystemPrompt,
                UserPromptTemplate = UrlRankingUserPromptTemplate,
                IsActive = true,
            },
        };

        // Upsert by Name. Editing the const strings in this file MUST take
        // effect on re-run — the old INSERT-only pattern silently no-oped
        // prompt edits, which hid a real bug. This path INSERTs new rows
        // and UPDATEs mutable columns on existing rows; Id / CreatedAt
        // are left alone. Admin edits via the UI are preserved as long as
        // the admin has not touched the seeded columns.
        var changed = 0;
        foreach (var tpl in templates)
        {
            var existing = await context.PromptTemplates
                .FirstOrDefaultAsync(p => p.Name == tpl.Name);
            if (existing is null)
            {
                context.PromptTemplates.Add(tpl);
                changed++;
                continue;
            }
            if (existing.Description != tpl.Description
                || existing.ContentTypeId != tpl.ContentTypeId
                || existing.SystemPrompt != tpl.SystemPrompt
                || existing.UserPromptTemplate != tpl.UserPromptTemplate
                || existing.IsActive != tpl.IsActive)
            {
                existing.Description = tpl.Description;
                existing.ContentTypeId = tpl.ContentTypeId;
                existing.SystemPrompt = tpl.SystemPrompt;
                existing.UserPromptTemplate = tpl.UserPromptTemplate;
                existing.IsActive = tpl.IsActive;
                changed++;
            }
        }
        return changed;
    }

    // ── ExtractionTemplate ────────────────────────────────────────────

    private static async Task<int> SeedExtractionTemplatesAsync(SailboatNexusContext context)
    {
        var boatListingType = await context.ContentTypes.FirstAsync(c => c.Name == "boat_listing");
        var sailboatSpecsType = await context.ContentTypes.FirstAsync(c => c.Name == "sailboat_specs");
        var boatListingPrompt = await context.PromptTemplates.FirstAsync(p => p.Name == "boat_listing_v1");
        var sailboatSpecsPrompt = await context.PromptTemplates.FirstAsync(p => p.Name == "sailboat_specs_v1");
        var defaultPolicy = await context.TruncationPolicies.FirstAsync(p => p.Name == "boat_listing_default");

        var templates = new[]
        {
            new ExtractionTemplate
            {
                Key = "boat_listing",
                DisplayName = "Boat Listing (General)",
                Description = "General boat listing extraction for marketplace sites.",
                ContentTypeId = boatListingType.Id,
                PromptTemplateId = boatListingPrompt.Id,
                TruncationPolicyId = defaultPolicy.Id,
                QualityWeightsJson = "{\"completeness\": 0.5, \"density\": 0.3, \"spam_penalty\": 0.2}",
                IsActive = true,
            },
            new ExtractionTemplate
            {
                Key = "sailboat_specs",
                DisplayName = "Sailboat Specifications",
                Description = "Manufacturer sailboat spec pages (sailboatdata.com and similar).",
                ContentTypeId = sailboatSpecsType.Id,
                PromptTemplateId = sailboatSpecsPrompt.Id,
                TruncationPolicyId = defaultPolicy.Id,
                QualityWeightsJson = "{\"completeness\": 0.6, \"density\": 0.3, \"spam_penalty\": 0.1}",
                IsActive = true,
            },
        };

        // Upsert by Key. Previous INSERT-only implementation silently
        // no-oped edits to QualityWeightsJson, PromptTemplateId, etc.
        // on re-run. Mirror the SeedPromptTemplatesAsync upsert shape so
        // template edits propagate across restarts.
        var existingByKey = await context.ExtractionTemplates
            .ToDictionaryAsync(t => t.Key);
        var changed = 0;
        foreach (var tpl in templates)
        {
            if (!existingByKey.TryGetValue(tpl.Key, out var existing))
            {
                context.ExtractionTemplates.Add(tpl);
                changed++;
                continue;
            }
            if (existing.DisplayName != tpl.DisplayName
                || existing.Description != tpl.Description
                || existing.ContentTypeId != tpl.ContentTypeId
                || existing.PromptTemplateId != tpl.PromptTemplateId
                || existing.TruncationPolicyId != tpl.TruncationPolicyId
                || existing.QualityWeightsJson != tpl.QualityWeightsJson
                || existing.IsActive != tpl.IsActive)
            {
                existing.DisplayName = tpl.DisplayName;
                existing.Description = tpl.Description;
                existing.ContentTypeId = tpl.ContentTypeId;
                existing.PromptTemplateId = tpl.PromptTemplateId;
                existing.TruncationPolicyId = tpl.TruncationPolicyId;
                existing.QualityWeightsJson = tpl.QualityWeightsJson;
                existing.IsActive = tpl.IsActive;
                changed++;
            }
        }
        return changed;
    }

    // ── FieldSchema ───────────────────────────────────────────────────
    //
    // Manifest shape: (name, type, required, desc, min, max, enum_group, aliases)
    // - name/type/required/desc/min/max/enum_group seed the matching FieldSchema columns.
    // - aliases (nullable string[]) is serialized to FieldSchema.AliasesJson when non-null.
    //   The Python validator (json_validator._lookup_field_value) checks every alias
    //   when matching the LLM's emitted keys, so the LLM can emit any of them and the
    //   validator routes the value to the canonical column.

    private static readonly (string name, string type, bool required, string? desc, double? min, double? max, string? group, string[]? aliases)[] BoatListingFields =
    {
        ("title", "string", true, "Full listing title exactly as shown", null, null, null, null),
        ("make", "string", true, "ONLY the manufacturer/brand name (e.g., Ranger, Catalina, Beneteau)", null, null, null, null),
        ("model", "string", true, "ONLY the model name/number (e.g., 29, 315 MKII, Oceanis 400)", null, null, null, null),
        ("year", "integer", false, "4-digit year as integer", 1800, 2030, null, null),
        ("price", "float", false, "Price as NUMBER only, no currency symbols (125000 not $125,000)", 0, 100_000_000, null, null),
        ("currency", "string", false, "Currency code (USD, EUR, GBP). Default USD for $.", null, null, null, null),
        ("length_overall", "float", false, "Length in feet as decimal", 0, 1000, null, null),
        ("beam", "float", false, "Beam/width in feet as decimal", 0, 200, null, null),
        ("draft", "float", false, "Draft in feet as decimal", 0, 100, null, null),
        ("displacement", "float", false, "Weight in pounds as number", 0, 10_000_000, null, null),
        ("location", "string", false, "Full location string (city, state, country)", null, null, null, null),
        ("city", "string", false, "City name only", null, null, null, null),
        ("state", "string", false, "State/province", null, null, null, null),
        ("country", "string", false, "Country name", null, null, null, null),
        ("description", "string", false, "Polished 2-4 paragraph marketing synthesis from seller prose + extracted structured fields. Paragraph breaks as the literal escape \\n\\n. NEVER emit 'null'/'None'/'N/A'/'-'/'unknown' or empty labels — omit unknown fields. Do NOT repeat specs captured elsewhere (dimensions, tanks, engine, equipment/electronics/safety arrays). Do NOT repeat sentences verbatim. Plain flowing paragraphs only — no bullets, headings, markdown, or LABEL:VALUE syntax. Target 150-350 words. Ground every claim in seller text or extracted fields.", null, null, null, null),
        ("hull_material", "string", false, "MUST be exactly one of the canonical hull materials. Pick the closest match for the PRIMARY hull material.", null, null, "hull_material", null),
        ("hull_configuration", "string", false, "MUST be exactly one of: Monohull, Catamaran, Trimaran.", null, null, "hull_configuration", null),
        ("keel_type", "string", false, "MUST be exactly one of the canonical keel types.", null, null, "keel_type", null),
        ("rig_type", "string", false, "MUST be exactly one of the canonical rig types.", null, null, "rig_type", null),
        ("mainsail_area", "float", false, "Mainsail area in square feet as number", 0, 100_000, null, null),
        ("jib_area", "float", false, "Jib/genoa (foretriangle) area in square feet as number", 0, 100_000, null, null),
        ("total_sail_area", "float", false, "Total sail area in square feet as number", 0, 100_000, null, new[] { "sail_area" }),
        ("engine_type", "string", false, "MUST be exactly one of the canonical engine types.", null, null, "engine_type", null),
        ("engine_make", "string", false, "Engine manufacturer (e.g., Yanmar, Perkins, Westerbeke)", null, null, null, null),
        ("engine_horsepower", "integer", false, "Engine HP as integer", 0, 10000, null, null),
        ("engine_year", "integer", false, "Engine year as integer", 1800, 2030, null, null),
        ("engine_hours", "integer", false, "Engine hours as integer (no 'hours' suffix)", 0, 100000, null, null),
        ("fuel_type", "string", false, "MUST be exactly one of: Diesel, Gasoline, Electric. If unknown, use null.", null, null, null, null),
        ("berths", "integer", false, "Number of sleeping positions as integer", 0, 50, null, null),
        ("heads", "integer", false, "Number of bathrooms as integer", 0, 20, null, null),
        ("cabins", "integer", false, "Number of cabins as integer", 0, 20, null, null),
        ("fuel_capacity", "float", false, "Fuel tank capacity in gallons as number", 0, 10000, null, null),
        ("water_capacity", "float", false, "Fresh water capacity in gallons as number", 0, 10000, null, null),
        ("holding_tank_capacity", "float", false, "Holding tank capacity in gallons as number", 0, 10000, null, null),
        ("main_image", "string", false, "URL of primary listing image", null, null, null, null),
        ("images", "array<string>", false, "Array of ALL image URLs", null, null, null, null),
        ("source_url", "string", false, "The current page URL", null, null, null, null),
        ("boat_type", "string", false, "e.g., Sailboat, Sloop, Cruiser", null, null, null, null),
        ("condition", "string", false, "MUST be exactly one of the canonical conditions.", null, null, "condition", null),
        ("broker_name", "string", false, "Dealer/broker name if shown", null, null, null, null),
        ("broker_phone", "string", false, "Contact phone number", null, null, null, null),
        ("broker_email", "string", false, "Contact email if shown", null, null, null, null),
        ("broker_company", "string", false, "Brokerage company name", null, null, null, null),
        ("seller_type", "string", false, "Dealer, Private, or Broker", null, null, null, null),
        ("external_listing_id", "string", false, "Listing ID from the source website", null, null, null, null),
        ("designer", "string", false, "Naval architect/designer name if mentioned", null, null, null, null),
        ("equipment", "array<string>", false, "Array of equipment strings (e.g., [Windlass, Furling system, Bimini])", null, null, null, null),
        ("electronics", "array<string>", false, "Array of electronics strings (e.g., [GPS chartplotter, Radar, VHF])", null, null, null, null),
        ("safety_equipment", "array<string>", false, "Array of safety items (e.g., [Life raft, EPIRB, Fire extinguisher])", null, null, null, null),
    };

    // sailboatdata.com manufacturer spec pages. Canonical names align with the
    // Python _normalize_spec_for_seed mapper and the .NET ExtractedBoatModel DTO.
    // Aliases capture the imperial/metric suffix variants (loa_ft, loa_m, sa_sqft,
    // hull_speed_knots, …) that the LLM emits when the page labels use those forms;
    // the validator routes them to the canonical key.
    private static readonly (string name, string type, bool required, string? desc, double? min, double? max, string? group, string[]? aliases)[] SailboatSpecsFields =
    {
        // Identity
        ("make",         "string",  true,  "Manufacturer brand / make ONLY (e.g., 'Catalina', 'Bristol', 'Cal'). Split from the model name when the page shows a combined title like 'CATALINA 22'.", null, null, null, null),
        ("model",        "string",  true,  "Model designation ONLY (e.g., '22', '40', '27'). Do NOT include the brand.", null, null, null, new[] { "model_name" }),
        ("manufacturer", "string",  false, "Manufacturing company (e.g., 'Catalina Yachts', 'Jensen Marine').", null, null, null, new[] { "manufacturer_name" }),
        ("builder",      "string",  false, "Builder / plant when different from manufacturer.", null, null, null, null),
        ("designer",     "string",  false, "Naval architect / designer.", null, null, null, null),

        // Provenance
        ("year_introduced", "integer", false, "First year of production (4-digit).",   1800, 2030,        null, new[] { "first_built" }),
        ("last_built",      "integer", false, "Final year of production (null if still in production).", 1800, 2030, null, null),
        ("number_built",    "integer", false, "Total units built.",                    0,    1_000_000,   null, new[] { "units_built" }),

        // Hull / rig (use existing enum groups)
        ("hull_type",      "string", false, "Hull / keel type. MUST be exactly one of the canonical keel types.", null, null, "keel_type", null),
        ("keel_type",      "string", false, "Keel type when the page distinguishes from hull_type. MUST be exactly one of the canonical keel types.", null, null, "keel_type", new[] { "hull_type_detailed" }),
        ("rig_type",       "string", false, "MUST be exactly one of the canonical rig types.", null, null, "rig_type", null),
        ("hull_material",  "string", false, "Primary hull construction material. MUST be exactly one of the canonical hull materials.", null, null, "hull_material", new[] { "construction" }),

        // Dimensions (canonical = imperial; metric + imperial-suffix variants aliased)
        ("length_overall",    "float", false, "Length overall in feet.",       0, 1000,      null, new[] { "loa", "loa_ft", "loa_m", "lod_ft", "lod_m" }),
        ("length_waterline",  "float", false, "Length at waterline in feet.",  0, 1000,      null, new[] { "lwl", "lwl_ft", "lwl_m" }),
        ("beam",              "float", false, "Beam in feet.",                 0, 200,       null, new[] { "beam_ft", "beam_m" }),
        ("draft",             "float", false, "Draft in feet (max when variable; use draft_min for the min/max split).", 0, 100, null, new[] { "draft_ft", "draft_m", "max_draft_ft", "max_draft_m" }),
        ("draft_min",         "float", false, "Minimum draft in feet when the model has a variable keel.", 0, 100, null, new[] { "min_draft_ft", "min_draft_m" }),
        ("displacement",      "integer", false, "Displacement in pounds.",     0, 10_000_000, null, new[] { "displacement_lb", "displacement_kg" }),
        ("ballast",           "integer", false, "Ballast in pounds.",          0, 10_000_000, null, new[] { "ballast_lb", "ballast_kg" }),
        ("ballast_type",      "string",  false, "Ballast material (lead, iron, etc.).", null, null, null, null),

        // Sail plan
        ("sail_area_total",       "integer", false, "Reported total sail area in sq ft (main + fore).", 0, 100_000, null, new[] { "sa_sqft", "sa_sqm", "sail_area_total_sqft", "sail_area_total_sqm" }),
        ("sail_area_reported",    "integer", false, "Manufacturer-reported sail area when it differs from fore+main sum.", 0, 100_000, null, null),
        ("sail_area_main",        "float",   false, "Mainsail area in sq ft.", 0, 100_000, null, new[] { "sail_area_main_sqft", "sail_area_main_sqm" }),
        ("sail_area_fore",        "float",   false, "Foretriangle sail area in sq ft.", 0, 100_000, null, new[] { "sail_area_fore_sqft", "sail_area_fore_sqm" }),
        ("i_measurement",         "float",   false, "Foretriangle height 'I' in feet.", 0, 500, null, new[] { "i_ft", "i_m" }),
        ("j_measurement",         "float",   false, "Foretriangle base 'J' in feet.",   0, 200, null, new[] { "j_ft", "j_m" }),
        ("p_measurement",         "float",   false, "Mainsail luff 'P' in feet.",       0, 500, null, new[] { "p_ft", "p_m" }),
        ("e_measurement",         "float",   false, "Mainsail foot 'E' in feet.",       0, 200, null, new[] { "e_ft", "e_m" }),
        ("mast_height",           "float",   false, "Mast height above DWL in feet.",   0, 500, null, new[] { "mast_height_from_dwl_ft", "mast_height_from_dwl_m" }),
        ("forestay_length",       "float",   false, "Estimated forestay length in feet.", 0, 500, null, new[] { "estimated_forestay_length_ft", "estimated_forestay_length_m" }),

        // Auxiliary power. aux_power_hp arrives as a free-form string like
        // 'Recommended 5 - 7'; the Python normalizer parses the low end into engine_power.
        ("engine_type",   "string",  false, "Auxiliary power type (Outboard, Inboard, Diesel, Gasoline, etc.).", null, null, "engine_type", new[] { "aux_power_type" }),
        ("engine_power",  "integer", false, "Auxiliary power in HP. If a range like '5 - 7' is given, use the low end.", 0, 10_000, null, new[] { "aux_power_hp" }),

        // Performance ratios
        ("sail_area_displacement_ratio", "float", false, "Sail area / displacement ratio.",   0, 1000, null, new[] { "sa_displacement_ratio" }),
        ("ballast_displacement_ratio",   "float", false, "Ballast / displacement ratio (%).", 0, 100,  null, null),
        ("displacement_length_ratio",    "float", false, "Displacement / length ratio.",      0, 1000, null, null),
        ("comfort_ratio",                "float", false, "Ted Brewer comfort ratio.",         0, 200,  null, null),
        ("capsize_screening_formula",    "float", false, "Capsize screening formula.",        0, 10,   null, null),
        ("stiffness_number",             "float", false, "S# performance number.",            0, 20,   null, new[] { "s_number" }),
        ("hull_speed",                   "float", false, "Theoretical hull speed in knots.",  0, 200,  null, new[] { "hull_speed_knots" }),
        ("pounds_per_inch_immersion",    "float", false, "Pounds per inch immersion.",        0, 100_000, null, null),

        // Accommodations (rare on sailboatdata, kept for pages that include them)
        ("berths",          "integer", false, "Number of sleeping positions.", 0, 50, null, null),
        ("cabins",          "integer", false, "Number of cabins.",             0, 20, null, null),
        ("heads",           "integer", false, "Number of heads.",              0, 20, null, null),
        ("headroom",        "float",   false, "Maximum cabin headroom in feet.", 0, 15, null, null),
        ("fuel_capacity",   "integer", false, "Fuel tank capacity in gallons.",  0, 10_000, null, null),
        ("water_capacity",  "integer", false, "Fresh water capacity in gallons.", 0, 10_000, null, null),

        // Narrative + image
        ("notes",              "string", false, "Editorial notes paragraph verbatim from the page. Preserve wording — do not summarize. Paragraph breaks as the literal escape \\n\\n.", null, null, null, null),
        ("main_image_url",     "string", false, "Primary photo URL from the sailboatdata page.", null, null, null, new[] { "image_url" }),
        ("sail_plan_image_url","string", false, "Rig / sail-plan diagram URL if separate.",      null, null, null, null),
    };

    private static async Task<int> SeedFieldSchemasAsync(SailboatNexusContext context)
    {
        var groupLookup = await context.EnumMappingGroups
            .ToDictionaryAsync(g => g.Name, g => g.Id);

        var changed = 0;
        changed += await SeedOneTemplateFieldsAsync(context, "boat_listing", BoatListingFields, groupLookup);
        changed += await SeedOneTemplateFieldsAsync(context, "sailboat_specs", SailboatSpecsFields, groupLookup);
        return changed;
    }

    private static async Task<int> SeedOneTemplateFieldsAsync(
        SailboatNexusContext context,
        string templateKey,
        (string name, string type, bool required, string? desc, double? min, double? max, string? group, string[]? aliases)[] manifest,
        IReadOnlyDictionary<string, int> groupLookup)
    {
        var template = await context.ExtractionTemplates
            .Include(t => t.FieldSchemas)
            .FirstAsync(t => t.Key == templateKey);

        var manifestNames = new HashSet<string>(manifest.Select(f => f.name));
        var existingByName = template.FieldSchemas.ToDictionary(f => f.FieldName);

        // Orphan cleanup: any FieldSchema attached to this template whose
        // name is no longer in the manifest is dropped, so removed fields
        // stop polluting the rendered {{field_list}}.
        var orphans = template.FieldSchemas
            .Where(f => !manifestNames.Contains(f.FieldName))
            .ToList();
        foreach (var orphan in orphans)
        {
            context.FieldSchemas.Remove(orphan);
        }

        var changed = orphans.Count;
        var order = 0;
        foreach (var (name, type, required, desc, min, max, group, aliases) in manifest)
        {
            order++;
            var enumGroupId = group != null && groupLookup.TryGetValue(group, out var gid)
                ? (int?)gid
                : null;
            var aliasesJson = aliases is { Length: > 0 } ? JsonSerializer.Serialize(aliases) : null;

            if (!existingByName.TryGetValue(name, out var existing))
            {
                context.FieldSchemas.Add(new FieldSchema
                {
                    ExtractionTemplateId = template.Id,
                    FieldName = name,
                    DataType = type,
                    Required = required,
                    Description = desc,
                    MinValue = min,
                    MaxValue = max,
                    EnumMappingGroupId = enumGroupId,
                    AliasesJson = aliasesJson,
                    DisplayOrder = order,
                });
                changed++;
                continue;
            }
            if (existing.DataType != type
                || existing.Required != required
                || existing.Description != desc
                || existing.MinValue != min
                || existing.MaxValue != max
                || existing.EnumMappingGroupId != enumGroupId
                || existing.AliasesJson != aliasesJson
                || existing.DisplayOrder != order)
            {
                existing.DataType = type;
                existing.Required = required;
                existing.Description = desc;
                existing.MinValue = min;
                existing.MaxValue = max;
                existing.EnumMappingGroupId = enumGroupId;
                existing.AliasesJson = aliasesJson;
                existing.DisplayOrder = order;
                changed++;
            }
        }
        return changed;
    }

    // ── CleaningRule ──────────────────────────────────────────────────
    // Verbatim copies of the five hardcoded regex patterns from the deleted
    // scraper_service/extraction/prompt_builder.py:66-128 (clean_content_for_extraction).

    private static readonly (string name, string pattern, string? desc, int priority)[] CleaningRulePatterns =
    {
        (
            "strip_footer_tag",
            @"<footer[^>]*>.*?</footer>",
            "Strip HTML <footer>...</footer> blocks to prevent LLM hallucination from footer content.",
            10
        ),
        (
            "strip_div_class_footer",
            @"<div[^>]*(class|id)=[""'][^""']*footer[^""']*[""'][^>]*>.*?</div>",
            "Strip <div class=\"...footer...\"> blocks.",
            20
        ),
        (
            "strip_div_class_foot",
            @"<div[^>]*(class|id)=[""'][^""']*foot[^""']*[""'][^>]*>.*?</div>",
            "Strip <div class=\"...foot...\"> blocks (shorter footer variants).",
            30
        ),
        (
            "strip_section_class_footer",
            @"<section[^>]*(class|id)=[""'][^""']*footer[^""']*[""'][^>]*>.*?</section>",
            "Strip <section class=\"...footer...\"> blocks.",
            40
        ),
        (
            "strip_copyright_line",
            @"(?:Copyright|©|\(C\))\s*\d{4}.*?(?:\n\n|\Z)",
            "Strip copyright lines (Copyright YYYY, © YYYY, (C) YYYY).",
            50
        ),
        (
            "strip_rights_reserved_line",
            @"(?:All [Rr]ights [Rr]eserved).*?(?:\n\n|\Z)",
            "Strip 'All Rights Reserved' lines.",
            60
        ),
        (
            "strip_legal_links_line",
            @"(?:Terms of (?:Service|Use)|Privacy Policy|Cookie Policy)\s*[|·\-/].*?(?:\n\n|\Z)",
            "Strip pipe-separated legal policy links.",
            70
        ),
        (
            "strip_social_follow_line",
            @"(?:Follow us on|Connect with us on)\s+(?:Facebook|Twitter|Instagram|LinkedIn).*?(?:\n\n|\Z)",
            "Strip social media follow prompts.",
            80
        ),
        (
            "strip_newsletter_signup",
            @"(?:Sign up for (?:our )?newsletter).*?(?:\n\n|\Z)",
            "Strip newsletter signup prompts.",
            90
        ),
        (
            "strip_nav_tag",
            @"<nav[^>]*>.*?</nav>",
            "Strip HTML <nav>...</nav> blocks.",
            100
        ),
        (
            "strip_ul_nav_class",
            @"<ul[^>]*(class|id)=[""'][^""']*nav[^""']*[""'][^>]*>.*?</ul>",
            "Strip <ul class=\"...nav...\"> menu blocks.",
            110
        ),
        (
            "strip_footer_link_farm",
            @"(?:<a[^>]*>[^<]*</a>\s*[|·\-/]\s*){5,}.*?(?:\n|\Z)",
            "Strip footer link farms (5+ consecutive pipe/bullet separated links).",
            120
        ),
    };

    private static async Task<int> SeedCleaningRulesAsync(SailboatNexusContext context)
    {
        // Global rules (no ExtractionTemplateId) — apply to every template.
        // Upsert by Name + delete orphans. Mirrors SeedFieldSchemasAsync:
        // editing a pattern in CleaningRulePatterns takes effect on the
        // next boot, and removing an entry deletes its row so stale rules
        // stop applying. Previous INSERT-only implementation silently
        // no-oped pattern edits, which hid the exact regex-drift issue we
        // care about.
        var manifestNames = new HashSet<string>(CleaningRulePatterns.Select(r => r.name));
        var existingByName = await context.CleaningRules
            .Where(r => r.ExtractionTemplateId == null)
            .ToDictionaryAsync(r => r.Name);

        var changed = 0;
        foreach (var (name, pattern, desc, priority) in CleaningRulePatterns)
        {
            if (!existingByName.TryGetValue(name, out var existing))
            {
                context.CleaningRules.Add(new CleaningRule
                {
                    Name = name,
                    Description = desc,
                    Pattern = pattern,
                    PatternType = "regex",
                    Action = "remove",
                    Priority = priority,
                    ExtractionTemplateId = null,
                    IsActive = true,
                });
                changed++;
                continue;
            }
            if (existing.Pattern != pattern
                || existing.Description != desc
                || existing.Priority != priority
                || existing.PatternType != "regex"
                || existing.Action != "remove"
                || existing.IsActive != true)
            {
                existing.Pattern = pattern;
                existing.Description = desc;
                existing.Priority = priority;
                existing.PatternType = "regex";
                existing.Action = "remove";
                existing.IsActive = true;
                changed++;
            }
        }

        foreach (var (name, row) in existingByName)
        {
            if (!manifestNames.Contains(name))
            {
                context.CleaningRules.Remove(row);
                changed++;
            }
        }
        return changed;
    }

    // ── SiteProfile ───────────────────────────────────────────────────

    private static async Task<int> SeedSiteProfilesAsync(SailboatNexusContext context)
    {
        const string domain = "sailboatdata.com";
        var specsTemplate = await context.ExtractionTemplates.FirstAsync(t => t.Key == "sailboat_specs");
        var desired = new SiteProfile
        {
            Domain = domain,
            Description = "The canonical sailboat manufacturer spec database. Uses a structured spec table " +
                          "that's easier to parse via direct DOM extraction than LLM extraction — the " +
                          "pre_extraction_hook reads the table and supplies its values to the LLM result.",
            ExtractionTemplateId = specsTemplate.Id,
            PreExtractionHook = "services.site_hooks.sailboatdata.extract_spec_table",
            IsActive = true,
        };

        // Upsert by Domain. Previous INSERT-only implementation silently
        // no-oped hook renames / extraction-template re-pointings.
        var existing = await context.SiteProfiles.FirstOrDefaultAsync(p => p.Domain == domain);
        if (existing is null)
        {
            context.SiteProfiles.Add(desired);
            return 1;
        }
        if (existing.Description != desired.Description
            || existing.ExtractionTemplateId != desired.ExtractionTemplateId
            || existing.PreExtractionHook != desired.PreExtractionHook
            || existing.IsActive != desired.IsActive)
        {
            existing.Description = desired.Description;
            existing.ExtractionTemplateId = desired.ExtractionTemplateId;
            existing.PreExtractionHook = desired.PreExtractionHook;
            existing.IsActive = desired.IsActive;
            return 1;
        }
        return 0;
    }
}
