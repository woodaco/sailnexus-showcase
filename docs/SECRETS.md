# Secrets & Configuration (Single Source of Truth)

SailNexus uses **one canonical secrets file** for local/dev and Docker deployments:

- **Canonical**: `.env` (gitignored)
- **Template**: `config/secrets.env.template` (safe to commit)
- **Override**: process environment variables (Kubernetes/CI/runtime injection)
- **Optional dev fallback**: .NET user-secrets (only used if `.env` isn’t present)

The backend loads `.env` automatically from the repo root if present, or from a custom path via:

- `SAILNEXUS_ENV_FILE=/path/to/sailnexus.env`

## What goes in the database vs secrets

- **Database (safe)**: endpoints, flags, tuning (e.g. Redis URL `redis://redis:6379`)
- **Secrets (never DB / never git)**: passwords, API keys, signing keys

## Common `.env` keys (examples)

These keys are **secrets** and are consumed by Docker Compose and/or mapped into ASP.NET configuration keys.
Do **not** put non-secret runtime configuration (URLs, models, feature toggles) in `.env` — those should be seeded into the database and edited in the admin UI.

- `SQL_PASSWORD`
- `REDIS_PASSWORD`
- `JWT_SECRET_KEY`
- `PYTHON_SCRAPER_API_KEY`
- `PYTHON_SCRAPER_SIGNING_SECRET` (or `REQUEST_SIGNING_SECRET`)
- `ADMIN_EMAIL` / `ADMIN_PASSWORD` (for initial SuperAdmin seeding)
- `SENDGRID_API_KEY` (optional)
- `TWILIO_ACCOUNT_SID` / `TWILIO_AUTH_TOKEN` (optional)

## Mapping into ASP.NET config

The backend bridges `.env` keys into the configuration keys used by the app. Examples:

- `JWT_SECRET_KEY` → `Jwt:Key`
- `PYTHON_SCRAPER_API_KEY` → `PythonScraperService:ApiKey`
- `PYTHON_SCRAPER_SIGNING_SECRET` or `REQUEST_SIGNING_SECRET` → `PythonScraperService:SigningSecret`
- `REDIS_PASSWORD` → `ConnectionStrings:RedisConnection` (as `localhost:6379,password=...` for local dev, unless `REDIS_CONNECTION_STRING` is provided)

If you deploy to Kubernetes, prefer injecting these as environment variables and/or Kubernetes `Secret` objects.
