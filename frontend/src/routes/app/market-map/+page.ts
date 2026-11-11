import type { PageLoad } from './$types';

// Bootstrap data load lives here so the layout has cluster + readiness in hand
// before the page render. Components fetch their own deeper data through
// marketMapStore once the page mounts (and abort on navigate away).
export const load: PageLoad = async () => {
  return {};
};
