// SvelteKit SSR + prerender config for adapter-static.
//
// `ssr = true` is required for the prerenderer to actually render page
// content into the emitted HTML. With `ssr = false`, adapter-static
// still writes an HTML file per route, but the body is just the empty
// `<div style="display: contents">…sveltekit start script…</div>`
// shell — which is exactly the 3132-byte SEO-dead output T-0470
// described. Turning SSR on means the prerenderer executes each page
// in Node, walks the component tree, and writes a real `<h1>` / `<p>` /
// meta-tag document to disk. Search engines and first paint then see
// the content; the client takes over via hydration after the JS lands.
//
// `prerender = 'auto'` lets descendant routes decide:
//  - Marketing/public routes set `export const prerender = true` in
//    their per-route `+page.ts` and are emitted as static HTML at
//    build time.
//  - Authenticated routes (`/app/**`, `/admin/**`) leave `prerender`
//    unset, so they fall back to client-rendered SPA behaviour after
//    the user authenticates.
//
// `+page.svelte` files that touch `window` / `localStorage` /
// `sessionStorage` outside of `onMount` / `$effect` callbacks would
// crash the prerenderer — those need to gate browser-only code behind
// `if (browser)` from `$app/environment`.
export const ssr = true;
export const prerender = 'auto';
