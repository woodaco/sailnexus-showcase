// /boat-listings — public catalog landing. Prerendered so the page ships
// with real HTML: title, hero copy, filter panel skeleton, TrustIndicators,
// and the SignupPrompt. The dynamic boat result grid hydrates from the API
// client-side after mount; until then, the prerendered shell already
// gives search engines a meaningful "Browse sailboats" document.
//
// All `window` / `localStorage` / `sessionStorage` accesses in this page
// are guarded by `browser` or live inside `$effect` callbacks, so the
// prerenderer (Node, no DOM) executes safely.
export const prerender = true;
