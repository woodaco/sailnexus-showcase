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
        url: new URL('http://localhost/app/privacy'),
        params: {},
        route: { id: '/app/privacy' },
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

async function renderPrivacy() {
  const Page = (await import('../../../routes/app/privacy/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Privacy Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  // Rendering

  describe('rendering', () => {
    it('renders the privacy policy heading', { timeout: 30000 }, async () => {
      await renderPrivacy();
      expect(screen.getByText('Privacy Policy')).toBeInTheDocument();
    });

    it('renders the page description', async () => {
      await renderPrivacy();
      expect(screen.getByText('How we protect and handle your data')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderPrivacy();
      const titleElements = document.querySelectorAll('title');
      const hasTitle = Array.from(titleElements).some(t => t.textContent?.includes('Privacy Policy'));
      expect(hasTitle).toBe(true);
    });
  });

  // Content

  describe('content', () => {
    it('renders Your Privacy Matters subheading', async () => {
      await renderPrivacy();
      expect(screen.getByText('Your Privacy Matters')).toBeInTheDocument();
    });

    it('renders Information We Collect section', async () => {
      // Headings are numbered like "1. Information We Collect" in the markup.
      await renderPrivacy();
      expect(screen.getByText(/Information We Collect/)).toBeInTheDocument();
    });

    it('renders How We Use Your Information section', async () => {
      await renderPrivacy();
      expect(screen.getByText(/How We Use Your Information/)).toBeInTheDocument();
    });

    it('renders Data Security section', async () => {
      await renderPrivacy();
      expect(screen.getByText(/Data Security/)).toBeInTheDocument();
    });

    it('renders Contact Us section', async () => {
      await renderPrivacy();
      expect(screen.getByText(/Contact Us/)).toBeInTheDocument();
    });

    it('displays the privacy email address', async () => {
      // The address appears in multiple places (body text + mailto link).
      await renderPrivacy();
      expect(screen.getAllByText(/privacy@sailnexus\.com/).length).toBeGreaterThan(0);
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('applies dark mode text classes on heading', async () => {
      await renderPrivacy();
      const heading = screen.getByText('Privacy Policy');
      expect(heading.className).toContain('dark:text-white');
    });

    it('applies dark mode prose class on content', async () => {
      await renderPrivacy();
      const prose = document.querySelector('.dark\\:prose-invert');
      expect(prose).toBeInTheDocument();
    });
  });
});
