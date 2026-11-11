import { describe, it, expect, vi } from 'vitest';

// /admin/config/semantic now consists of a +page.ts that 307-redirects to
// /admin/config/ai/semantic — no Svelte component is mounted client-side.
// Verify the redirect contract instead of rendering a page.

vi.mock('@sveltejs/kit', () => ({
  redirect: (status: number, location: string) => {
    const err = new Error(`Redirect ${status} → ${location}`) as Error & {
      status: number;
      location: string;
    };
    err.status = status;
    err.location = location;
    return err;
  }
}));

describe('Admin Config Semantic page', () => {
  it('redirects to /admin/config/ai/semantic with HTTP 307', async () => {
    const { load } = await import('../../../routes/admin/config/semantic/+page');
    try {
      load();
      throw new Error('load() did not throw a redirect');
    } catch (err) {
      const e = err as Error & { status?: number; location?: string };
      expect(e.status).toBe(307);
      expect(e.location).toBe('/admin/config/ai/semantic');
    }
  });
});
