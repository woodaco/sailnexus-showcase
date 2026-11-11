import { vi, describe, it, expect, beforeEach } from 'vitest';
import { render } from '@testing-library/svelte';
import { tick } from 'svelte';

if (!Element.prototype.animate) {
  (Element.prototype as any).animate = function () {
    return {
      cancel() {}, finish() {}, pause() {}, play() {}, reverse() {},
      onfinish: null, finished: Promise.resolve(), currentTime: 0, playState: 'finished'
    };
  };
}

function flushPromises() {
  return new Promise<void>((resolve) => setTimeout(resolve, 0));
}

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: new URL('http://localhost/admin/moderation'),
        params: {}, route: { id: '/admin/moderation' },
        status: 200, error: null, data: {}, form: null
      });
      return () => {};
    }
  }
}));

vi.mock('$lib/stores/toastStore.svelte', () => ({
  notifications: { add: vi.fn(), remove: vi.fn(), clear: vi.fn(), all: [] },
  toastStore: {
    success: vi.fn(),
    error: vi.fn(),
    warning: vi.fn(),
    info: vi.fn(),
    boat: vi.fn(),
    clear: vi.fn(),
    add: vi.fn()
  },
  success: vi.fn(),
  error: vi.fn(),
  warning: vi.fn(),
  info: vi.fn(),
  boat: vi.fn(),
  clear: vi.fn()
}));

vi.mock('$lib/utils/logger', () => {
  const scopedLogger = { info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(), log: vi.fn() };
  return {
    logger: {
      info: vi.fn(), warn: vi.fn(), error: vi.fn(), debug: vi.fn(),
      scoped: vi.fn(() => scopedLogger), api: vi.fn()
    }
  };
});

vi.mock('$lib/services/apiService', () => ({
  apiService: {
    get: vi.fn(),
    post: vi.fn(),
    put: vi.fn(),
    delete: vi.fn()
  }
}));

vi.mock('$lib/services/extractionReviewService', () => ({
  getPendingReviews: vi.fn(),
  getReviews: vi.fn(),
  getReviewById: vi.fn(),
  approveReview: vi.fn(),
  rejectReview: vi.fn(),
  bulkApprove: vi.fn(),
  bulkReject: vi.fn()
}));

// Complex child components — mock out so we only exercise the page shell.
vi.mock('$lib/components/admin/scrapers/extraction/DomReplayViewer.svelte', () => ({ default: vi.fn() }));

vi.mock('$lib/components/ui/tabs', () => ({
  Root: vi.fn(), List: vi.fn(), Content: vi.fn(), Trigger: vi.fn()
}));
vi.mock('$lib/components/ui/dialog', () => ({
  Root: vi.fn(), Trigger: vi.fn(), Content: vi.fn(), Header: vi.fn(),
  Title: vi.fn(), Description: vi.fn(), Footer: vi.fn(), Close: vi.fn()
}));
vi.mock('$lib/components/ui/checkbox', () => ({ Root: vi.fn() }));

import ModerationPage from '../../../routes/admin/moderation/+page.svelte';
import { apiService } from '$lib/services/apiService';
import * as extractionReviewService from '$lib/services/extractionReviewService';

describe('Admin Moderation Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    type Mockable = { mockResolvedValue: (v: unknown) => unknown };
    (apiService.get as unknown as Mockable).mockResolvedValue({ success: true, data: { items: [], totalCount: 0 } });
    (apiService.post as unknown as Mockable).mockResolvedValue({ success: true, data: {} });
    (extractionReviewService.getPendingReviews as unknown as Mockable).mockResolvedValue({
      items: [], totalCount: 0, page: 1, pageSize: 50, totalPages: 0
    });
  });

  async function renderPage() {
    const result = render(ModerationPage);
    await tick();
    await flushPromises();
    await tick();
    return result;
  }

  it('renders without crashing', async () => {
    await renderPage();
    expect(document.body).toBeTruthy();
  });

  it('renders without throwing when the page component mounts', async () => {
    // The document title moved to the parent +layout.svelte. Just verify the
    // page itself renders into the DOM.
    await renderPage();
    expect(document.body.childElementCount).toBeGreaterThan(0);
  });
});
