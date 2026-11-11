// Homepage — prerendered at build time so search engines and first paint
// see fully-rendered HTML (title, meta, hero copy, feature blurbs) instead
// of the legacy JS-only SvelteKit shell. Closes T-0470 for `/`.
//
// The page's `$effect` that redirects authenticated users to `/app` is
// guarded by `browser` and only runs after hydration, so prerendering in
// Node is safe.
export const prerender = true;
