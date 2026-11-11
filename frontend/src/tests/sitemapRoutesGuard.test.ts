/**
 * sitemapRoutesGuard.test.ts — regression guard: every public route
 * (a top-level dir under src/routes/ that contains a +page.svelte file)
 * must appear in STATIC_ROUTES inside sitemap.xml/+server.ts.
 *
 * The test reads the routes directory from the filesystem and does a
 * plain string-contains check against the sitemap source — no SvelteKit
 * module imports needed.
 */

import { existsSync, readFileSync, readdirSync } from 'node:fs';
import { join } from 'node:path';
import { describe, expect, it } from 'vitest';

const ROUTES_DIR = join(__dirname, '../routes');
const SITEMAP_FILE = join(ROUTES_DIR, 'sitemap.xml', '+server.ts');

// Non-public top-level route prefixes to exclude from the sitemap check
const EXCLUDED_PREFIXES = [
  'app',
  'admin',
  'auth',
  'checkout',
  'login',
  'register',
  'forgot-password',
  'reset-password',
  'mfa',
  'subscription',
  'boat-listings',
  'boats',
  'voyage',
  'sitemap.xml',
];

/**
 * Returns true if a top-level route directory name is "public" —
 * i.e. not excluded and not a SvelteKit special directory.
 */
function isPublicRouteName(name: string): boolean {
  if (name.startsWith('+') || name.startsWith('[')) return false;
  if (EXCLUDED_PREFIXES.includes(name)) return false;
  return true;
}

/**
 * Enumerates every top-level directory under routes/ that contains a
 * +page.svelte file and is not in the excluded list.
 */
function enumeratePublicRouteNames(): string[] {
  const entries = readdirSync(ROUTES_DIR, { withFileTypes: true });
  return entries
    .filter(d => d.isDirectory())
    .filter(d => isPublicRouteName(d.name))
    .filter(d => existsSync(join(ROUTES_DIR, d.name, '+page.svelte')))
    .map(d => d.name);
}

describe('sitemap routes guard', () => {
  it('every public route with +page.svelte appears in STATIC_ROUTES', () => {
    const sitemapSource = readFileSync(SITEMAP_FILE, 'utf-8');
    const publicRoutes = enumeratePublicRouteNames();

    // Sanity: we expect at least the known public routes to be found
    expect(publicRoutes.length, 'found public routes on disk').toBeGreaterThan(0);

    for (const routeName of publicRoutes) {
      const routePath = `/${routeName}`;
      expect(
        sitemapSource,
        `STATIC_ROUTES is missing ${routePath} (public route ${routeName}/+page.svelte exists but is not listed in the sitemap)`
      ).toContain(routePath);
    }
  });
});
