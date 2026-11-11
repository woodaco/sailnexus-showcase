import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render, screen } from '@testing-library/svelte';
import { tick } from 'svelte';

// Polyfill Web Animations API for happy-dom (used by Svelte transitions).
if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {},
      finish() {},
      pause() {},
      play() {},
      reverse() {},
      onfinish: null,
      finished: Promise.resolve(),
      currentTime: 0,
      playState: 'finished'
    };
  };
}

/** Flush all pending microtasks (resolved promises). */
function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/app/terms'),
        params: {},
        route: { id: '/app/terms' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Helpers

async function renderTerms() {
  const Page = (await import('../../../routes/app/terms/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Terms Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  // Rendering

  describe('rendering', () => {
    it('renders the terms of service heading', { timeout: 30000 }, async () => {
      await renderTerms();
      expect(screen.getByText('Terms of Service')).toBeInTheDocument();
    });

    it('renders the page description', async () => {
      await renderTerms();
      expect(screen.getByText('Terms and conditions for using SailNexus')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderTerms();
      const titleElements = document.querySelectorAll('title');
      const hasTitle = Array.from(titleElements).some(t => t.textContent?.includes('Terms of Service'));
      expect(hasTitle).toBe(true);
    });
  });

  // Content

  describe('content', () => {
    it('renders Terms and Conditions subheading', async () => {
      await renderTerms();
      expect(screen.getByText('Terms and Conditions')).toBeInTheDocument();
    });

    it('renders Acceptance of Terms section', async () => {
      // Headings are numbered like "1. Acceptance of Terms" in the markup.
      await renderTerms();
      expect(screen.getByText(/Acceptance of Terms/)).toBeInTheDocument();
    });

    it('renders Acceptable Use section', async () => {
      // The "Use License" test was renamed to match the actual heading,
      // which is "4. Acceptable Use".
      await renderTerms();
      expect(screen.getByText(/Acceptable Use/)).toBeInTheDocument();
    });

    it('renders Disclaimer section', async () => {
      await renderTerms();
      expect(screen.getByText(/Disclaimer of Warranties/)).toBeInTheDocument();
    });

    it('renders Limitation of Liability section', async () => {
      // Production heading is "8. Limitation of Liability", not "Limitations".
      // The phrase also appears inline elsewhere in the page, so accept one
      // or more matches rather than requiring exactly one.
      await renderTerms();
      expect(screen.getAllByText(/Limitation of Liability/).length).toBeGreaterThan(0);
    });

    it('renders Contact Information section', async () => {
      await renderTerms();
      expect(screen.getByText(/Contact Information/)).toBeInTheDocument();
    });

    it('displays the legal email address', async () => {
      await renderTerms();
      expect(screen.getByText(/legal@sailnexus\.com/)).toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('applies dark mode text classes on heading', async () => {
      await renderTerms();
      const heading = screen.getByText('Terms of Service');
      expect(heading.className).toContain('dark:text-white');
    });

    it('applies dark mode prose class on content', async () => {
      await renderTerms();
      const prose = document.querySelector('.dark\\:prose-invert');
      expect(prose).toBeInTheDocument();
    });
  });
});
