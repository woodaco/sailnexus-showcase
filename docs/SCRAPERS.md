# Scrapers — Adding a New Source

How to add a new boat-listing site to the scraping rotation. Covers:
configuration row vs reusable template, the Crawl4AI knobs that
matter, the LLM extraction schema, anti-bot strategy, URL discovery,
and the test-once → schedule flow.

For the pipeline these scrapers run inside, see
[PYTHON_SCRAPER_ARCHITECTURE.md](./PYTHON_SCRAPER_ARCHITECTURE.md).
For anti-bot details, [ANTI_BOT.md](./ANTI_BOT.md).

## The mental model

A **scraper** in SailNexus is a `ScraperConfiguration` row + a set of
target URLs. The Python worker reads the row, fetches each URL via
`AntiBotFetcher`, runs LLM extraction against the markdown, and
emits listings onto `scraper:listings`. There is **no Python code
checked in per-site** — adding a site means adding a row.

## Two ways to add a site

### A) Quick: clone an existing config from the admin UI

`/admin/scrapers` lists every `ScraperConfiguration`. Click any
row → **Save As Template** → then **Create From Template** → adjust
fields → save. Fastest path; uses the existing site's Crawl4AI
knobs as your starting point.

### B) Reusable: define a `ScraperTemplate`

If you'll add several similar sites, build a `ScraperTemplate`
first. Templates carry the Crawl4AI config + a set of typed
**parameters** (`ScraperTemplateParameter`) that get filled in
when creating a config from the template.

Template parameter fields:

| Field | Notes |
|---|---|
| `Name` | machine key |
| `Type` | `ParameterType ∈ { Text, Number, Url, Enum, Boolean, MultilineText }` |
| `DisplayName`, `HelpText`, `PlaceholderText` | UI |
| `ValidationRegex`, `MinValue`, `MaxValue`, `AllowedValues` | constraints |
| `DisplayOrder`, `Group`, `IsAdvanced` | layout |

`ScraperTemplate.ConfigurationJson` is the full template body —
substituted at config-creation time.

## Anatomy of a `ScraperConfiguration`

`Models/Scrapers/ScraperConfiguration.cs`:

```
Core:
  Name, Description, TargetUrl, IsActive
  ScheduleCron, IntervalMinutes, BatchSize
  PageDelay (ms), TimeoutSeconds

Crawl4AI (JSON columns):
  BrowserConfig
  CrawlerRunConfig
  DiscoveryConfig
  DomainConfig
  ExtractionConfig

Auto-approval:
  AutoApproveEnabled         (default: false)
  AutoApproveMinQuality      (default: 0.9)
  AutoApproveMinConfidence   (default: 0.85)

Adaptive learning:
  LearnedRulesJson  → { avoidSelectors, validationRules,
                        parsingRules, fallbackRules }
                      (see ADAPTIVE_LEARNING.md)

Boat-specs sidequest:
  BoatSpecsEnabled, SpecsTargetSites, BoatSpecsSchema

FKs:
  ScraperTemplateId       — optional template lineage
  LlmGeneratedTemplateId  — LLM-authored config provenance
```

## The five Crawl4AI configs that matter

### 1. `BrowserConfig`

```json
{
  "browserType": "chromium",
  "headless": true,
  "userAgent": "Mozilla/5.0 ... Chrome/120 ...",
  "viewport": { "width": 1280, "height": 800 }
}
```

Anti-bot fingerprint comes from `browser/stealth.py` +
`browser/user_agents.py` (one canonical stealth init script,
one UA registry) — the user-agent set here is a starting point
that the stealth layer may override.

### 2. `CrawlerRunConfig`

```json
{
  "waitUntil": "networkidle",
  "simulateUser": true,
  "magic": true,
  "extractionMode": "Llm",
  "extractionStrategy": {
    "instruction": "Extract every boat listing on the page ..."
  }
}
```

`SimulateUser` + `Magic` are Crawl4AI's built-in anti-bot
heuristics — leave them on unless you know the site doesn't need
them.

### 3. `ExtractionConfig` (`ExtractionSchema`)

`DTOs/Scrapers/ExtractionSchema.cs`. **Not JSON Schema** — a custom
CSS-selector schema:

```json
{
  "container": ".boat-card",
  "fields": {
    "title":  { "selector": ".title",       "attr": "text" },
    "price":  { "selector": ".price",       "attr": "text" },
    "year":   { "selector": ".year",        "attr": "text" },
    "url":    { "selector": "a.detail-link", "attr": "href" },
    "image":  { "selector": "img.hero",     "attr": "src"  }
  },
  "requiredFields": ["title", "price", "url"],
  "optionalFields": ["year", "image"],
  "metadata": { }
}
```

The LLM extractor uses this as **structure hints** — it can fall
back to LLM-only extraction if selectors miss, but having concrete
selectors massively improves cost + speed. New site? Open the page
in Chrome DevTools, copy stable selectors, iterate.

### 4. `DiscoveryConfig`

```json
{
  "urlPatterns": ["*/boats-for-sale/*", "*/listings/*"],
  "maxPages": 50,
  "scoreThreshold": 0.6
}
```

Controls which links found on a seed page get queued for fetching.
`ScoreThreshold` gates against the URL-classification model (see
below) — pages classified as `listing` with confidence ≥ threshold
are queued; `search` / `other` pages are skipped unless the
discovery pattern explicitly matches.

### 5. `DomainConfig`

```json
{
  "targetDomains": ["yachtworld.com", "www.yachtworld.com"],
  "keywords": ["sail", "sailboat", "yacht"]
}
```

Hard-bounds the crawler so it can't wander off-site if a listing
links to YouTube / Facebook / etc.

## Anti-bot — the auto path

There's no `anti_bot_strategy` column on `ScraperConfiguration`.
Strategy is set per-request via
`ScrapingRequest.anti_bot_strategy` and defaults to **`"auto"`** —
the adaptive learner picks direct-HTTP first, falls back to
FlareSolverr on detection. See
[ANTI_BOT.md](./ANTI_BOT.md#fetch-strategy) for `"auto" |
"force_flaresolverr" | "direct_only"`.

If a specific site needs forced FlareSolverr, set
`Config.anti_bot_strategy = "force_flaresolverr"` in the
`StartScrapeRequest` from the admin UI's "Run" action — don't
hardcode it on the row, the learner is usually right.

## URL classification (the discovery brain)

URLs found during a crawl get classified by
`UrlClassificationPattern` (`Models/SemanticIntelligence/`). Each
template (the canonicalized URL shape — wildcards over IDs +
slugs) carries:

- `Category` ∈ `listing | model | search | other`
- `ScoreEma` (running mean)
- `Confidence` (Wilson lower-bound)
- `SupportCount`, `PositiveOutcomes`, `NegativeOutcomes`
- `IsBlacklisted`, `IsUserOverride`

After every extraction, Python POSTs to
`/api/url-classification/outcome` (API-key auth) with the URL +
extraction result → the controller updates the matching template's
stats. A `UrlPatternQdrantSyncJob` (Hangfire) mirrors high-
confidence templates into Qdrant for fast nearest-template lookup
on cold URLs.

**Effect**: a new scraper learns its own URL patterns within a few
runs. Listing-detail URLs get auto-promoted; tag pages and
pagination get deprioritized.

## Sites currently scraped

Seeded in `Data/ScraperDataSeeder.cs`:

- **YachtWorld** — `https://www.yachtworld.com/boats-for-sale/type-sail/`, 180-min interval.
- **SailboatListings** — `https://www.sailboatlistings.com/sailboats_for_sale/`, 240-min interval.
- (More follow the same pattern — check the seeder file for the
  current list.)

Adding to the seeder makes the config show up on a fresh DB. For
existing deployments, add the row via the admin UI; export to
the seeder when you're ready to bake it in.

## Workflow

```
1. /admin/scrapers → "New scraper" or "Save as template + Create from template"
2. Fill Crawl4AI configs (BrowserConfig, CrawlerRunConfig, ...)
3. Define ExtractionSchema (Chrome DevTools → CSS selectors)
4. Click "Test URL" — runs ONE fetch + extraction, no scheduling
   • Inspect captured HTML + extraction result
   • Iterate selectors / extraction prompt
5. Save (still IsActive = false) — listing won't run on schedule yet
6. Click "Run now" → produces a real ScraperRun
   • Tail logs:  ./scripts/dev.sh logs python-scraper
   • Watch UI:   /admin/scrapers/{id} → Runs tab
7. Quality check: AutoApprove thresholds default to 0.9 quality /
   0.85 confidence. New scrapers usually start below 0.9 — listings
   land in human review queue
8. Adaptive learning kicks in: extraction failures publish
   "rule_proposed" on scraper:learning_rules (see ADAPTIVE_LEARNING.md)
9. After a few runs of clean output: flip IsActive = true, set
   schedule (cron or interval), increase AutoApproveEnabled
```

## Frontend admin

| Component | Purpose |
|---|---|
| `routes/admin/scrapers/+page.svelte` | List page (filter by status, search) |
| `routes/admin/scrapers/[id]/+page.svelte` | Detail with Overview / Settings / Runs tabs |
| `ScraperConfigurationForm` | CRUD form for all Crawl4AI sections |
| `TestUrlModal` | Trigger single-URL fetch + show result |
| `SaveAsTemplateModal` | Promote a config to a template |
| `CreateFromTemplateWizard` | Fill parameters → produce config |

Store: `frontend/src/lib/stores/scraperStore.svelte.ts` (list +
detail + run history) + `scraperTemplateStore.svelte.ts` (templates).

## Operational notes

- **`AutoApproveEnabled = false` is the safe default** for new
  scrapers. Listings land in `/admin/extraction-review` for human
  approval. Only flip true once you've watched it run for a few
  days.
- **`AutoApproveMinQuality` / `…MinConfidence`** are floors, not
  ceilings — bumping them filters more aggressively. Quality
  ≥ 0.9 typically means "all required fields extracted, no
  validation failures."
- **A scraper hitting >5% extraction failures** kicks the adaptive
  learner — rules accumulate on its `LearnedRulesJson` automatically
  (see [ADAPTIVE_LEARNING.md](./ADAPTIVE_LEARNING.md)). You don't
  have to edit JSON by hand.
- **Don't `IsActive = true` two scrapers for the same domain** —
  they share an anti-bot rate-limit bucket and will throttle each
  other. The admin UI warns you when this happens.
- **Blacklisting a URL template** (`IsBlacklisted = true` in
  `UrlClassificationPattern`) is permanent — un-set via the admin
  UI or directly in the DB.

## File map

| Concern | Path |
|---|---|
| Config entity | `Models/Scrapers/ScraperConfiguration.cs` |
| Template entity | `Models/Scrapers/ScraperTemplate.cs`, `ScraperTemplateParameter.cs` |
| Extraction schema | `DTOs/Scrapers/ExtractionSchema.cs` |
| URL classification | `Models/SemanticIntelligence/UrlClassificationPattern.cs`, `Controllers/UrlClassification/UrlClassificationController.cs` |
| Seeder | `Data/ScraperDataSeeder.cs` |
| Admin controllers | `Controllers/Scrapers/ScraperManagementController.cs`, `ScraperRunController.cs`, `ScraperTemplateController.cs`, `ScraperAdminController.cs` |
| Frontend admin | `frontend/src/routes/admin/scrapers/`, `frontend/src/lib/components/admin/scrapers/` |
| Frontend stores | `frontend/src/lib/stores/scraperStore.svelte.ts`, `scraperTemplateStore.svelte.ts`, `scraperMetricsStore.svelte.ts` |
