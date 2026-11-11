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
        url: new URL('http://localhost/admin/semantic-health'),
        params: {}, route: { id: '/admin/semantic-health' },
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

vi.mock('$lib/services/signalrService.svelte', () => ({
  signalrService: { on: vi.fn(), off: vi.fn(), start: vi.fn().mockResolvedValue(undefined) }
}));

vi.mock('$lib/stores/semanticStore.svelte', () => ({
  semanticStore: {
    clusters: [],
    error: null,
    lastFetch: null,
    loading: false,
    loadClusters: vi.fn(),
    loadReadiness: vi.fn(),
    analyzeAllListings: vi.fn(),
    updateAnalysisProgress: vi.fn()
  }
}));

// Complex semantic admin components that pull charts and heavy deps — stub out.
vi.mock('$lib/components/semantic/admin', () => ({
  PipelineStatusVisualization: vi.fn(),
  ClusterExplorer: vi.fn(),
  SemanticEmptyState: vi.fn(),
  SystemDiagnosticsPanel: vi.fn()
}));

import SemanticHealthPage from '../../../routes/admin/semantic-health/+page.svelte';
import { semanticStore } from '$lib/stores/semanticStore.svelte';

describe('Admin Semantic Health Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    type Mockable = { mockResolvedValue: (v: unknown) => unknown };
    (semanticStore.loadClusters as unknown as Mockable).mockResolvedValue(undefined);
    (semanticStore.loadReadiness as unknown as Mockable).mockResolvedValue({
      clusterCount: 0, totalListings: 0, analyzedListings: 0
    });
    (semanticStore.analyzeAllListings as unknown as Mockable).mockResolvedValue(undefined);
  });

  async function renderPage() {
    const result = render(SemanticHealthPage);
    await tick();
    await flushPromises();
    await tick();
    return result;
  }

  it('renders without crashing', async () => {
    await renderPage();
    expect(document.body).toBeTruthy();
  });

  it('sets the document title', async () => {
    await renderPage();
    const titleEl = document.querySelector('title');
    expect(titleEl?.textContent).toContain('Semantic Intelligence');
  });

  it('calls semanticStore.loadReadiness on mount', async () => {
    await renderPage();
    expect(semanticStore.loadReadiness).toHaveBeenCalled();
  });
});
