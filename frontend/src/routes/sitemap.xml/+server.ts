/**
 * sitemap.xml — emits a static XML sitemap at build time listing every
 * published codex entry slug plus the canonical marketing routes. W9-7.
 *
 * Prerendered: SvelteKit's static adapter rasterises this endpoint at
 * `npm run build`, fetching the constellation graph endpoint (which returns
 * every published codex entry slug) once and emitting a static
 * `sitemap.xml` next to `app.html` in the dist tree.
 *
 * Build-time API base falls back to localhost so dev builds and CI builds
 * resolve without extra env wiring; for production set
 * `VITE_PUBLIC_API_URL` (already wired through `frontend/src/lib/config.ts`).
 */

import type { RequestHandler } from './$types';
import { config } from '$lib/config';

export const prerender = true;

interface ConstellationEntry {
  slug: string;
}

interface ApiEnvelope<T> {
  success: boolean;
  data?: T;
}

const STATIC_ROUTES: readonly string[] = [
  '/',
  '/about',
  '/browse',
  '/contact',
  '/faq',
  '/help',
  '/learn',
  '/pricing',
  '/privacy',
  '/support',
  '/terms'
];

function escapeXml(s: string): string {
  return s
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&apos;');
}

export const GET: RequestHandler = async ({ fetch }) => {
  // Prefer the build-time origin so dev / staging / prod all generate a
  // sitemap whose <loc>s point at the same host the SPA is served from.
  const origin = config.apiUrl || 'https://sailnexus.com';

  let entrySlugs: string[] = [];
  try {
    const apiBase = config.apiUrl || 'http://localhost:7107';
    const response = await fetch(`${apiBase}/api/atlas/entries/all`);
    if (response.ok) {
      const body = (await response.json()) as ApiEnvelope<ConstellationEntry[]>;
      if (body.success && Array.isArray(body.data)) {
        entrySlugs = body.data.map((e) => e.slug).filter((s): s is string => typeof s === 'string');
      }
    }
  } catch {
    // Build-time fetch can fail when the backend isn't reachable (e.g.,
    // CI builds the frontend without the stack). Emit a sitemap with the
    // static routes only so the build still produces a valid file.
  }

  const urls: string[] = [];
  for (const route of STATIC_ROUTES) {
    urls.push(`<url><loc>${escapeXml(origin + route)}</loc></url>`);
  }
  for (const slug of entrySlugs) {
    urls.push(
      `<url><loc>${escapeXml(`${origin}/app/atlas/entry/${slug}`)}</loc></url>`
    );
  }

  const xml = `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${urls.join('\n')}
</urlset>`;

  return new Response(xml, {
    headers: {
      'content-type': 'application/xml; charset=utf-8',
      'cache-control': 'public, max-age=3600'
    }
  });
};
