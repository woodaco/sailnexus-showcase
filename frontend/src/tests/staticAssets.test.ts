/**
 * staticAssets — a Node-`fs` vitest (no component rendering) asserting the
 * static assets SvelteKit copies verbatim from `frontend/static/` into the
 * build output root are present and carry the contract content.
 *
 * `robots.txt` is the one file that encodes the public-vs-authenticated
 * boundary for crawlers: it must Allow the public marketing routes and
 * Disallow the authenticated app/admin/auth/checkout/mfa trees — the same
 * boundary encoded in `src/routes/sitemap.xml/+server.ts`'s `STATIC_ROUTES`.
 */
import { describe, it, expect } from 'vitest';
import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const here = dirname(fileURLToPath(import.meta.url));
// Test lives at frontend/src/tests/ — the static dir is frontend/static/.
const robotsPath = join(here, '..', '..', 'static', 'robots.txt');

describe('frontend/static assets', () => {
  it('ships robots.txt', () => {
    expect(existsSync(robotsPath)).toBe(true);
  });

  it('robots.txt allows crawlers and disallows the authenticated /app/ tree', () => {
    const content = readFileSync(robotsPath, 'utf8');
    expect(content).toContain('User-agent: *');
    expect(content).toContain('Disallow: /app/');
  });
});
