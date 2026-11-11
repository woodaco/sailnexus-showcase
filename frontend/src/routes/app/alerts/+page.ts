import type { PageLoad } from './$types';

// This page renders the standalone Price Alerts view.
// Previously redirected to /app/notifications?tab=alerts, but the standalone
// page has proper data-testid attributes required for E2E tests.
export const load: PageLoad = () => {
    // No redirect - render the +page.svelte directly
    return {};
};
