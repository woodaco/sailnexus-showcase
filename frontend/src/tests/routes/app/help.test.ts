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
        url: new URL('http://localhost/app/help'),
        params: {},
        route: { id: '/app/help' },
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

async function renderHelp() {
  const Page = (await import('../../../routes/app/help/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Help Page', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  // Rendering

  describe('rendering', () => {
    it('renders the help page heading', { timeout: 30000 }, async () => {
      await renderHelp();
      expect(screen.getByText('Help & Support')).toBeInTheDocument();
    });

    it('renders the page description', async () => {
      await renderHelp();
      expect(screen.getByText('Get help with using SailNexus')).toBeInTheDocument();
    });

    it('sets the page title', async () => {
      await renderHelp();
      const titleElements = document.querySelectorAll('title');
      const hasTitle = Array.from(titleElements).some(t => t.textContent?.includes('Help & Support'));
      expect(hasTitle).toBe(true);
    });
  });

  // Help Content

  describe('help content', () => {
    it('renders the FAQ section', async () => {
      // The h2 is "Frequently Asked Questions", not a literal "FAQ" label.
      await renderHelp();
      expect(screen.getByText('Frequently Asked Questions')).toBeInTheDocument();
    });

    it('renders the contact support section', async () => {
      await renderHelp();
      expect(screen.getByText('Contact Support')).toBeInTheDocument();
    });

    it('renders the getting started section', async () => {
      // The help page uses "Getting Started" instead of "User Guide".
      await renderHelp();
      expect(screen.getByText('Getting Started')).toBeInTheDocument();
    });

    it('displays the support email address', async () => {
      await renderHelp();
      expect(screen.getByText('support@sailnexus.com')).toBeInTheDocument();
    });

    it('renders at least one FAQ question', async () => {
      // The separate "Find answers to commonly asked questions" description
      // was removed; the accordion jumps straight into individual questions.
      await renderHelp();
      expect(
        screen.getByText(/How do I get started with SailNexus\?/)
      ).toBeInTheDocument();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('applies dark mode text classes on heading', async () => {
      await renderHelp();
      const heading = screen.getByText('Help & Support');
      expect(heading.className).toContain('dark:text-white');
    });

    it('applies dark mode text classes on description', async () => {
      await renderHelp();
      const desc = screen.getByText('Get help with using SailNexus');
      expect(desc.className).toContain('dark:text-neutral-300');
    });
  });
});
