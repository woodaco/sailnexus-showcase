# Testing

SailNexus has five distinct test types, three compose stacks that
take turns behind a mutex, and one shared in-process factory for
fast .NET integration. This doc is the operational handbook.

For E2E specifics (Reqnroll syntax, Playwright debugging),
`Tests/E2E/README.md` is the authoritative deep-dive.

## Test taxonomy

| Type | Where | Stack? | Command |
|---|---|---|---|
| **.NET unit** | `Tests/Unit/**/*Tests.cs` | no | `dotnet test --filter "Category!=Integration&Category!=Database&Category!=E2E"` |
| **.NET integration** | `Tests/Integration/**/*Tests.cs` | `sailnexus-test` | `./scripts/test-stack.sh test` |
| **.NET architecture** | `Tests/Unit/Architecture/` (NetArchTest) | no | `dotnet test --filter "Category=Architecture"` |
| **Python unit** | `scraper_service/tests/` | no (one-shot container) | `./scripts/dev.sh pytest tests/ -q` |
| **Frontend unit** | `frontend/src/**/__tests__/*.test.ts` (Vitest) | no | `cd frontend && npm test` |
| **Frontend types** | (svelte-check) | no | `cd frontend && npm run check` |
| **E2E** | `Tests/E2E/Features/*.feature` (Reqnroll + Playwright + xUnit) | `sailnexus-e2e` | `./scripts/e2e-stack.sh test` |
| **E2E smoke** | (subset, `TestCategory=smoke`) | `sailnexus-e2e` | `./scripts/e2e-stack.sh test --filter "Category=E2E&TestCategory=smoke"` |

## The stack mutex

Three compose projects share the `sailnexus-llm` external network
and the managed-LLM container namespace:

- `sailnexus` — dev (via `dev.sh`)
- `sailnexus-test` — .NET integration (via `test-stack.sh`)
- `sailnexus-e2e` — E2E (via `e2e-stack.sh`)

Running two at once causes reconciler thrash, port collisions, and
confused fixture state. `scripts/_stack-lock.sh` enforces a
PID-validated lock at `/run/lock/sailnexus-<project>.lock` (fallback
`/tmp/`).

- **CI** waits for a dev-held lock (heartbeat every minute, max 15 min by default; a timeout names the holder).
- **Dev** refuses if a CI lock is alive (override:
  `STACK_FORCE_TEARDOWN=1`).
- Two CI runs serialise.
- Stale locks (dead owner PID) auto-reap.

**Never call `docker compose -p sailnexus … up` directly** — it
bypasses the lock. Always go through the three wrappers.

## .NET unit tests

Standard xUnit. Categories used:

- `Unit` (default — no category) — pure logic, no I/O.
- `Architecture` — NetArchTest rules under
  `Tests/Unit/Architecture/`. Enforces things like "Service may not
  inject Manager" (see [CLEANUP_CONVENTIONS.md](./CLEANUP_CONVENTIONS.md)).
- `Integration` — exclude these; they need the test stack.
- `Database` — same.
- `E2E` — same.

Run:

```bash
dotnet test --filter "Category!=Integration&Category!=Database&Category!=E2E"
```

A test class is implicitly `Unit` unless it carries
`[Trait("Category", "Integration")]` or similar.

## .NET integration tests

Two flavors that share `Category=Integration`:

### In-process: `TestWebApplicationFactory`

For most integration tests — `Tests/Integration/**`. Uses an
in-memory SQLite DB + mocked external services
(`IPythonScraperService`, `ICacheService`, `ISignalRBroadcaster`,
…). Faster + parallel-safe.

```csharp
var factory = new TestWebApplicationFactory(
    useRealDatabase: false,      // in-memory SQLite
    mockExternalServices: true   // mock Python, Redis, LLM
);
var client      = factory.CreateAuthenticatedClient(userId: "test-user");
var adminClient = factory.CreateAdminClient();
```

`CreateAuthenticatedClient` mints a real JWT against the test
signing key — exercises the full auth pipeline. `CreateAdminClient`
adds the `Admin` role claim.

### Real-stack: `sailnexus-test` compose project

For tests that need a real SQL Server / Redis / Python (e.g.
`ScraperStreamConsumerService` against a real Redis stream). The
test-stack wrapper handles everything:

```bash
./scripts/test-stack.sh test
```

It:

1. Acquires the stack-mutex lock.
2. `docker compose -p sailnexus-test … up -d` (rebuilds backend
   container first if needed).
3. Waits for healthchecks.
4. Runs `dotnet test --filter "Category=Integration"`.
5. Tears down the stack.
6. Releases the lock.

Pass extra `dotnet test` args after `test`:

```bash
./scripts/test-stack.sh test --filter "FullyQualifiedName~ScraperStream"
```

**Never** run a parallel `dotnet test` against the same stack —
`ResetTestDataAsync` truncates the shared DB and stomps the other
run mid-scenario.

## Python tests

Two modes — both run inside a one-shot scraper container so they
share the production Python image:

```bash
# Mutex-aware one-shot pytest. Does NOT bring up dev infra.
./scripts/dev.sh pytest tests/ -q

# Subset:
./scripts/dev.sh pytest tests/anti_bot -q
./scripts/dev.sh pytest tests/extraction -q -k cloudflare
```

`PYTHON_TEST_MODE=true` is set automatically by the wrapper —
disables external service connections (LLM, Qdrant, Redis), uses
mock config instead of fetching from the .NET backend.

Python tests **do not** acquire a stack lock — they run inside an
ephemeral `docker compose run --rm` container with `--no-deps` so
they can't accidentally bring up dev infra alongside a running
e2e/test stack.

## Frontend tests

Vitest + Svelte testing-library. Stores have full-shape assertion
fixtures under `frontend/src/lib/stores/__tests__/` — copy the
existing pattern (`toMatchObject` works fine for new tests; some
fixtures pre-date strict equality and use `toEqual`).

```bash
cd frontend
npm test                  # vitest run
npm run test:watch        # vitest dev
npm run check             # svelte-check (type errors)
npm run lint              # eslint
```

For UI-level frontend work (E2E paths a user takes), the .NET E2E
suite drives the running frontend via Playwright — that's where
golden-path UI assertions live, not in Vitest.

## E2E tests

Stack: Reqnroll (BDD) + Playwright + xUnit. Located in `Tests/E2E/`:

```
Tests/E2E/
├── Features/           # .feature files (Auth, User, Admin, Boats, …)
├── Steps/              # Step definitions (Given/When/Then bindings)
├── PageObjects/        # Page Object Model classes
├── Fixtures/           # Browser + server lifecycle
├── Hooks/              # Before/After scenario hooks
├── Helpers/            # Auth, waiting, screenshots
└── Configuration/      # Local + CI settings
```

Run via wrapper (acquires the mutex, rebuilds the backend
container, brings the `sailnexus-e2e` stack up):

```bash
./scripts/e2e-stack.sh test                     # all E2E
./scripts/e2e-stack.sh test --filter "Category=E2E&TestCategory=smoke"
./scripts/e2e-stack.sh test --filter "Category=E2E&TestCategory=p0"
./scripts/e2e-stack.sh test --filter "FullyQualifiedName~Login"
./scripts/e2e-stack.sh test --filter "Category=E2E&TestCategory=admin"
```

Headed mode (see the browser):

```bash
E2E_HEADLESS=false ./scripts/e2e-stack.sh test --filter "..."
```

VS Code's Test Explorer goes through MSBuild's `BeforeTargets=VSTest`
hook → `e2e-stack.sh up` automatically. Bypass with
`-p:SkipE2EStack=true` or `SAILNEXUS_SKIP_E2E_STACK=true` when the
stack is already current.

### Test priorities

E2E features tag scenarios:

- `@smoke` — login + dashboard + one search. Run on every PR.
- `@p0` — critical flows (auth, checkout, alert subscribe).
- `@p1` — important but non-blocking.
- `@admin` — admin surface.

Filter via `TestCategory=`.

### Debugging flaky E2E

Memory rule: reproduce the failure manually with Playwright in
headed mode **first**. Don't add `force: true`, polling loops,
generation counters, or route mocks to make tests pass — tests
must mirror real user behavior. If a test is racy, the production
flow probably is too. See
`Tests/E2E/README.md#debugging` for the full debug playbook.

Known full-suite pollution: 17–23 stochastic flakes per run +
a reproducible 30-min hang after "Recovery code becomes invalid
after use." All clusters pass individually. Run by feature
filter, not as one big run.

## Two test environments

The .NET app distinguishes two environment names:

- `Testing` — in-process `TestWebApplicationFactory` (unit /
  integration). Uses in-memory SQLite, mocked externals.
- `E2E` — the `sailnexus-e2e` Docker stack. Real SQL Server,
  Redis, Python scraper, but with deterministic seed data + an
  E2E-only managed-LLM bootstrap (`E2ELlmBootstrapHostedService`).

Use `IHostEnvironment.IsAnyTestEnvironment()` for "disable for
tests" gates — **never** hardcode `== "Testing"`, you'll skip
E2E mode silently.

## CI

GitHub Actions:

- **Push / PR** — unit tests on every branch. Fast feedback.
- **`workflow_dispatch`** with `run_integration_tests=true` — runs
  the integration + E2E jobs, each guarded by a concurrency group
  `sailnexus-stack-${{ runner.name }}` so stack-mutex
  serialisation extends to queue-level.
- **`e2e-flaky`** — separately tagged flaky scenarios; allowed to
  fail without blocking.

CI mode is auto-detected via `$CI` / `$GITHUB_ACTIONS` and the
stack mutex switches from refuse-on-conflict to wait-on-conflict
(heartbeat every minute, max 15 minutes unless `STACK_WAIT_MAX_SECONDS` says otherwise; on timeout it exits naming the holding stack).

## Fixture / seed data

- `TestWebApplicationFactory` seeds a deterministic admin
  (`admin@test.local`) + sample boats / scrapers via a
  `TestDataSeeder` invoked from the factory's `Configure`.
- `sailnexus-test` and `sailnexus-e2e` stacks share the same
  seeders but against real DBs. `ResetTestDataAsync` truncates +
  reseeds between scenarios.
- For Voyage / Adaptive Learning / Atlas tests, the seeders
  generate scenario-specific fixtures (e.g. user with N journey
  events, scraper with M proposed rules).

Never modify seed data inside a test — use the per-scenario
fixture helpers under `Tests/E2E/Helpers/` or build fresh entities
in the test body. Cross-test mutation of seed rows is the most
common cause of flake.

## Frequent commands

```bash
# Stack status — what's actually running?
./scripts/dev.sh status
./scripts/e2e-stack.sh status
./scripts/test-stack.sh status

# Run dotnet-format / linters on staged
pre-commit run --all-files

# Audit checks (file size caps, manager/service direction, etc.)
bash scripts/audit/run-all.sh

# Generate frontend types from running backend swagger
cd frontend && npm run generate-types
```

## Gotchas

- **Don't run `dotnet test` directly against the e2e stack** —
  parallel invocations break it. Always `./scripts/e2e-stack.sh test`.
- **`PYTHON_TEST_MODE` doesn't disable auth** — failed / missing
  API keys still return 401 in tests, just like prod.
- **The mocked `IPythonScraperService` in `TestWebApplicationFactory`
  is a happy-path stub.** Tests that need failure modes must
  construct a real mock with their own setup.
- **E2E tests are NOT for component testing.** If you can write
  the assertion as a Vitest test against a Svelte component, do
  that. E2E is for "user journey through 3+ pages."
- **Stack rebuild gotcha**: `e2e-stack.sh up` rebuilds the
  backend container by default. If you've only changed test code
  (no backend changes), this is unnecessary churn — but it's the
  safe default. Don't skip it without a reason.
