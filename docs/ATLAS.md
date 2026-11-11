# Atlas — Knowledge Base

The Atlas is SailNexus's in-app sailing encyclopedia, interactive lab
catalog, and historical-voyage atlas, fused with semantic search over
all content. It's surfaced at `/app/atlas/*` and produces XP-based
user progression.

## Content model

Eight content tables under `Models/Atlas/`:

| Entity | What it is |
|---|---|
| `Pillar` | One of 15 fixed top-level domains: Fundamentals, Boat Anatomy, Seamanship, Navigation, Weather, COLREGS, Safety, Passage-Making, Racing, Boat Systems, History, Iconic Boats, Geography, Culture, Regulations. Each maps to an IAU constellation code (e.g. `UMi`, `Ori`) for the visual "constellation" navigator. |
| `Topic` | Mid-level grouping within a Pillar (e.g. *Seamanship → Knots, Docking, Anchoring*). 2–6 per pillar typically. |
| `CodexEntry` | The atomic article. MDX body with embedded Svelte components. Has hero image, difficulty tier (Deckhand → Master), estimated read time, visual kind (Text / Diagram / Animation / 3D / Video / Map / InteractiveLab), JSON arrays for tags, prerequisites, related entries, boat-spec anchors, and source citations. Vector-indexed (see below). |
| `InteractiveLab` | Hands-on mini-experience: knot tyer, points-of-sail radial, sail-trim simulator, COLREGS scenario, weather routing, celestial nav, docking/anchoring sim, heavy-weather decision tree, buoyage recognition. Schema-validated `ConfigJson` per lab kind. XP reward on first completion + replay bonus. |
| `GlossaryTerm` | Sailing nomenclature (halyard, clew, luff, ballast ratio). Carries short definition (hover bubble) + long definition (drawer), aliases JSON for synonym matching, rarity (Common → Legendary; drives styling + XP), optional FK to a CodexEntry. |
| `Quiz` + `QuizQuestion` | Assessment tied to entries. Driving Mastered state on `UserCodexEntryState` (≥80% required). |
| `FamousVoyage` + `VoyageWaypoint` | Historical voyages (e.g. Slocum's Spray, 1895). Waypoints kinded (`Departure`, `Port`, `Discovery`, `Event`, `Arrival`) and ordered. |
| `HistoricalPort` | Named port with historical significance. Lat/long + description. |

### Progression tables

| Entity | What it tracks |
|---|---|
| `UserAtlasProgress` | Cumulative XP, current rank (0–6: Deckhand → MasterMariner), totals for entries read / labs completed / glossary terms learned. |
| `UserCodexEntryState` | Per-entry: `Unread → InProgress → Read → Mastered`. |
| `UserGlossaryTermState` | Which terms the user has "learned" (hover-discovered or quizzed). |
| `UserInteractiveLabState` | Per-lab: `NotStarted → InProgress → Completed → Mastered` + best score. |
| `UserFamousVoyageVisit`, `UserHistoricalPortVisit` | Map interactions (XP nudges). |

### Authoring source

`AtlasAuthoringJob.Source ∈ {SeedImport, WikipediaImport,
BowditchImport, UscgImport, NoaaImport, LlmAuthoring,
CommunitySubmission}` with status state
`Queued → Fetching → Rewriting → AwaitingReview → Published | Rejected | Failed`.
Used for tracking ingestion provenance.

## Content pipeline

### Seeded packs (the only path live in MVP)

`AtlasContentSeedRunner` runs at startup (idempotent). It discovers
20+ content packs (`*ContentPack.cs`, `*ExpansionPack.cs`) under
`Services/Atlas/ContentPacks/`, each defining:

- Pillars (15, fixed — packs upsert)
- Topics
- CodexEntry stubs (slug, title, summary, hardcoded MDX body)
- GlossaryTerm stubs
- Quizzes
- FamousVoyages + waypoints
- HistoricalPorts

Upsert key is `slug`. **Changing seed data updates the existing
row** — preserving FKs from user-progress tables.

### Future / inactive

- `LlmAuthoring` (LLM-generated articles) — enum exists, no pipeline
  wired yet.
- `CommunitySubmission` (user-submitted content) — same.

## Semantic indexing

Every `CodexEntry` carries `ContentHash` (SHA-256 of title + summary +
body), `LastIndexedAt`, `IndexVersion`, `IndexFailureCount` — the same
indexing-state pattern as `BoatListing`.

`Services/Atlas/AtlasIndexingService.cs` (`IAtlasIndexingService`):

- Fire-and-forget enqueue via `EnqueueIndexAsync(int codexEntryId)`.
- Computes `ContentHash`; skips if unchanged.
- HTTPs the embedded body to the Python semantic service at
  `POST /api/v1/semantic/embed-atlas-entries`.
- Updates `LastIndexedAt` + `IndexVersion` on success, or bumps
  `IndexFailureCount` on failure.
- Stats endpoint: `GET /api/v1/semantic/atlas-index-stats`.

A nightly reconcile sweep retries entries with non-zero
`IndexFailureCount`.

## Ask the Bosun (RAG)

`AtlasBosunController` (`/api/atlas/bosun`) is the user-facing Q&A
surface:

```
POST /api/atlas/bosun/ask  { "question": "..." }
     ↓
calls Python POST /api/v1/semantic/bosun/ask
     ↓
Python: Qdrant vector retrieval over embedded CodexEntries
     ↓
Python: local LLM generates an answer with citations
     ↓
returns BosunAnswerDto { question, answer, citations[{entryId, slug, title, summary, score}] }
```

**Graceful fallback**: if the Python service is unreachable, the
controller falls back to keyword search (word overlap on
`Title + Summary + Tags`) so the panel never returns blank — useful
during scraper restarts.

## Frontend surface

Routes under `frontend/src/routes/app/atlas/`:

| Route | Component |
|---|---|
| `/app/atlas` | Constellation map (entry point, all pillars visualised on the celestial sphere) |
| `/app/atlas/pillar/[slug]` | Pillar landing — topic tiles + entry grid, constellation badge |
| `/app/atlas/constellation` | Pillar-group navigator (alt view of the entry point) |
| `/app/atlas/entry/[slug]` | CodexEntry reader: MDX render, hero image, citations, "Launch Lab" CTA if linked |
| `/app/atlas/lab/[slug]` | InteractiveLab launcher (lab-specific Svelte component dispatched by `kind`) |
| `/app/atlas/glossary` | GlossaryTerm browser + search (with rarity styling) |
| `/app/atlas/history` | Famous voyages timeline + historical port map (Leaflet) |
| `/app/atlas/bosun` | Q&A chat surface (calls `/api/atlas/bosun/ask`) |
| `/app/atlas/progress` | Rank + XP dashboard |

State: `frontend/src/lib/stores/atlasStore.svelte.ts` (Svelte 5 runes).
Components: `frontend/src/lib/components/atlas/`.

### Glossary highlighting

The frontend boots the entire `GlossaryTerm` list and wraps known
terms inline in any MDX body via a Trie-based renderer
(`GlossaryHighlightRenderer`). Aliases JSON drives synonym matching.
Hovering a highlighted term opens a popover (short definition);
clicking opens the drawer (long definition + "read more" if a
`LinkedCodexEntry` exists).

## XP, ranks, mastery

XP is earned by:

- Reading entries → `UserCodexEntryState.Status = Read`.
- Mastering entries → `Mastered` (requires linked Quiz ≥80%).
- Learning glossary terms (rarity-weighted).
- Completing labs (first-completion + replay-bonus).
- Visiting voyages/ports.

Ranks (computed from cumulative XP — **not persisted**, derived in
`AtlasProgressionCalculator`):

```
0 Deckhand → 1 Sailor → 2 Mate → 3 Skipper → 4 Captain → 5 Voyager → 6 Master Mariner
```

Rule of thumb: changing rank thresholds is a code change, not a
database change.

## SignalR

The Atlas does **not** have its own hub. Real-time XP gains and rank
advances flow through `NotificationHub`'s per-user group as
`AtlasXpAwarded` / `AtlasRankAdvanced` events (parallel to the
Voyage subsystem — see [VOYAGE.md](./VOYAGE.md)).

## File map

| Concern | Path |
|---|---|
| Entities | `Models/Atlas/*` |
| Manager | `Managers/Concrete/AtlasManager.cs` (interface: `IAtlasManager`) |
| Controllers | `Controllers/Atlas/AtlasController.cs`, `AtlasBosunController.cs` |
| Seeding | `Services/Atlas/AtlasContentSeedRunner.cs`, `Services/Atlas/ContentPacks/*` |
| Indexing | `Services/Atlas/AtlasIndexingService.cs` |
| Progression | `Services/Atlas/AtlasProgressionCalculator.cs` |
| Bosun RAG (Py) | `scraper_service/api/atlas_routes.py`, `scraper_service/semantic/atlas_*.py` |
| Frontend | `frontend/src/lib/components/atlas/`, `frontend/src/routes/app/atlas/` |
| Store | `frontend/src/lib/stores/atlasStore.svelte.ts` |

## Adding new content

1. Pick or create a `ContentPack` under
   `Services/Atlas/ContentPacks/` (one file per pack, named by domain).
2. Add CodexEntry / GlossaryTerm / Quiz / Voyage stubs with **stable
   slugs** — the seeder upserts on slug; renaming a slug breaks
   user-progress FKs.
3. Body MDX can embed Svelte components — they must be registered in
   the frontend's `MdxComponents` map.
4. Build the backend; the seeder runs idempotently on startup. The
   indexer picks up new entries on the next nightly reconcile (or
   immediately on a deliberate enqueue).
5. If the entry has a linked Lab: implement the lab Svelte component
   under `frontend/src/lib/components/atlas/labs/` and register the
   `kind` in the lab launcher dispatch table.

## Adding a new InteractiveLab kind

1. Add the kind to `InteractiveLabKind` enum.
2. Define a JSON config schema (validated frontend-side).
3. Implement the Svelte component under
   `frontend/src/lib/components/atlas/labs/`.
4. Register it in the lab launcher's `kind → component` map.
5. Seed at least one `InteractiveLab` row with that kind in a
   content pack — the lab won't be discoverable until it's seeded.
