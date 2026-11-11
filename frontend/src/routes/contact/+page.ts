// /contact — static contact-form landing. Prerendered so the page ships
// as real HTML (title, hero copy, form labels, support email blocks)
// crawlable without JS. Form submission and the mailto handoff run on
// the client after hydration. All `window` references in the page sit
// inside event handlers, which never execute during prerender.
export const prerender = true;
