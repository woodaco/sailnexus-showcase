# EF Migrations Troubleshooting

The dual-context (`SailboatNexusContext` + `IdentityContext`) setup
has one specific failure mode that costs an afternoon if you don't
recognize it. This doc captures it + the dev workflow inside the
Docker stack.

## Where to run migrations

Migrations run **inside the backend container** — the project is
Docker-only and there's no host-side `dotnet run`:

```bash
./scripts/dev.sh shell                            # interactive shell in backend container
# inside container:
dotnet ef migrations add MyMigration --context SailboatNexusContext --output-dir Migrations/SailboatNexus
dotnet ef database update --context SailboatNexusContext
```

You can run them on the host instead **only if** your host has the
.NET SDK *and* you set the same connection strings the container
uses — usually not worth it.

## The "migrations missing" trap

### Symptoms

- `dotnet ef migrations list` returns "No migrations were found"
  even though files exist under `Migrations/`.
- `dotnet ef database update` reports "Done" but creates no tables
  (only `__EFMigrationsHistory`).
- Generated migration script is suspiciously small (only the
  history table — ~295 bytes).
- The app boots but the DB has only Hangfire + identity scaffolding.

### Root cause

`.csproj` whitelists migration source files explicitly:

```xml
<Compile Include="Migrations/SailboatNexus/*.cs" />
<Compile Include="Migrations/Identity/*.cs" />
```

If `dotnet ef migrations add` runs **without** `--output-dir`, the
files land in `Migrations/` (the default), and the `<Compile>`
patterns don't pick them up. EF's tooling reads from compiled
assemblies — so migrations not in the compile graph are invisible.

### Fix

Always pass `--output-dir`:

```bash
# Main application data context
dotnet ef migrations add MyMigration \
    --context SailboatNexusContext \
    --output-dir Migrations/SailboatNexus

# Identity context
dotnet ef migrations add MyMigration \
    --context IdentityContext \
    --output-dir Migrations/Identity
```

Then apply:

```bash
dotnet ef database update --context SailboatNexusContext
dotnet ef database update --context IdentityContext
```

If migrations already exist in the wrong folder, move them:

```bash
mv Migrations/2026*.cs            Migrations/SailboatNexus/
mv Migrations/SailboatNexusContextModelSnapshot.cs Migrations/SailboatNexus/
```

…and re-run `dotnet ef migrations list` to confirm discovery.

## Expected folder layout

```
Migrations/
├── SailboatNexus/
│   ├── {timestamp}_*.cs
│   ├── {timestamp}_*.Designer.cs
│   └── SailboatNexusContextModelSnapshot.cs
└── Identity/
    ├── {timestamp}_*.cs
    ├── {timestamp}_*.Designer.cs
    └── IdentityContextModelSnapshot.cs
```

Each context gets exactly **one** snapshot file at the root of its
folder.

## Verification — don't trust "Done"

After every migration:

```bash
# 1. EF can see them
dotnet ef migrations list --context SailboatNexusContext
dotnet ef migrations list --context IdentityContext

# 2. Generated script has real DDL (not just history table)
dotnet ef migrations script --context SailboatNexusContext --output /tmp/check.sql
wc -l /tmp/check.sql       # should be hundreds of lines, not 5

# 3. DB actually has the tables
# From the backend container:
/opt/mssql-tools/bin/sqlcmd \
    -S sqlserver -U sa -P "$SQL_SA_PASSWORD" \
    -d SailboatNexus \
    -Q "SELECT COUNT(*) FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE='BASE TABLE'"
# OR from the host:
docker exec sailnexus-sqlserver /opt/mssql-tools/bin/sqlcmd \
    -S localhost -U sa -P "$SQL_SA_PASSWORD" \
    -d SailboatNexus -Q "..."
```

There is no LocalDB in this project — SQL Server runs in the
`sqlserver` compose service. Connection strings come from `.env` /
user-secrets ([SECRETS.md](./SECRETS.md)).

## Cascade and decimal-precision rules

Two recurring runtime / migration failures, both fixable in the
mapping:

- **Decimal precision warnings** — always set explicitly:
  `.HasPrecision(18, 2)`.
- **"Cycle in cascade paths"** errors at migration time — set
  `DeleteBehavior.SetNull` or `DeleteBehavior.Restrict` on at least
  one side of the cycle. Never rely on the default cascade.

```csharp
builder.HasOne(e => e.RelatedEntity)
    .WithOne()
    .HasForeignKey<Entity>(e => e.RelatedEntityId)
    .OnDelete(DeleteBehavior.SetNull);
```

See the corresponding section in [CLAUDE.md](../CLAUDE.md#entity-framework).

## Down migrations

Repo policy ([CLEANUP_CONVENTIONS.md](./CLEANUP_CONVENTIONS.md) +
memory): **no down-migration recreations of removed code.** When
you `Remove-Migration` to throw a draft away, EF will scaffold a
down migration restoring removed tables — delete that and rewrite the
schema cleanly forward. Don't ship a `Down()` body that recreates
columns or tables we deliberately removed.

## Debug recipes

```bash
# Compare snapshot to current model (forces re-detection)
dotnet ef migrations add Probe --context SailboatNexusContext --output-dir Migrations/SailboatNexus
# If the generated migration is empty: snapshot matches model. Remove it.
dotnet ef migrations remove --context SailboatNexusContext

# Inspect EF target assembly + context discovery
dotnet ef dbcontext info --context SailboatNexusContext
dotnet ef dbcontext info --context IdentityContext

# List migrations + applied status against the live DB
dotnet ef migrations list --context SailboatNexusContext
```

## TL;DR

1. Always run inside the backend container (`./scripts/dev.sh shell`).
2. Always pass `--output-dir Migrations/<ContextFolder>` to
   `migrations add`.
3. Always verify with `migrations list` + a count of real tables —
   not the "Done" message.
4. Decimal precision + cascade behavior must be explicit.
5. No down-migration recreations of deleted schema.
