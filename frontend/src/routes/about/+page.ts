// /about — static "who we are" copy. Prerendered at build time so search
// engines and first paint see the real headings, mission, and pillar
// cards instead of the legacy JS-only SvelteKit shell. Closes T-0470
// for this route.
export const prerender = true;
