# Frontend (SailNexus SvelteKit)

Area-specific guidance auto-loaded by Claude Code when it reads files under
`frontend/`. Supplements the root `CLAUDE.md`.

## Stack

- **SvelteKit 5** with Svelte 5 runes (`$state`, `$derived`, `$effect`)
- **Vite** dev server on port 5173 (HMR)
- **TypeScript strict**; `npm run check` must pass before any commit
- **Vitest** for unit tests (`npm test`)
- **Playwright** for E2E (under `Tests/E2E/` in the repo root, not here)
- **Tailwind** + **shadcn-svelte**
- **Leaflet + GSAP** for the voyage globe
- **SignalR client** for realtime updates

## Key conventions

- **Runes, not stores**, for component-local state. Top-level shared state
  lives in `src/lib/stores/*.svelte.ts` using `$state` rune.
- **API calls** go through `src/lib/services/apiService.ts` — never `fetch`
  directly from a component.
- **SignalR client** is `src/lib/services/signalrService.svelte.ts`. Event
  names in `src/lib/constants/signalr.ts`.
- **Backend types** surface via `npm run generate-enums` (see
  `scripts/generate-enum-types.js`). Do not hand-copy enums.
- **A11y is not optional.** Svelte-check will flag missing roles, unbound
  labels, key-less pointer handlers. Fix them; never silence them.

## Verify commands for this area

```
cd frontend && npm run check              # typecheck + svelte-check
cd frontend && npm test -- --run          # vitest
cd frontend && npm test -- --run <pattern>  # filtered vitest
```

## Deploy lifecycle

Most edits in `src/` are picked up by Vite HMR — no container restart
needed. Exceptions that require `docker compose restart frontend`:
- `package.json`, `pnpm-lock.yaml`, `package-lock.json`
- `vite.config.ts`, `svelte.config.js`
- `tsconfig*.json`

## What NOT to do

- No new `<script>` without `lang="ts"`
- No `any` in new code — use `unknown` and narrow
- No direct DOM mutation — use bindings / runes
- No inline styles for anything beyond ephemeral prototyping (Tailwind + CSS
  vars are the contract)
- No fetching in `onMount` without an abort-signal cleanup
