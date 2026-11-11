// /pricing — prerendered at build time. Plan tiers, FAQ, and the
// comparison table are all driven by static data so the route produces
// the same HTML for every visitor. Subscription store interactions and
// the authStore-aware "Current plan" badge run after client hydration.
export const prerender = true;
