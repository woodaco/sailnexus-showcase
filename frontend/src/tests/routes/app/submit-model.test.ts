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

// Mock component helpers
// In Svelte 5, compiled component default exports are constructor functions.
// Leaf mocks render nothing; passthrough mocks render children into the DOM.

/** Mock for leaf components (no children to render). */
function makeMockComponent() {
  const fn = function($$anchor: any, $$props?: any) {} as any;
  fn.$$render = () => '';
  fn.render = () => ({ html: '', head: '' });
  return fn;
}

/** Mock for wrapper components that need to render children into the DOM. */
function makePassthroughComponent() {
  const fn = function($$anchor: any, $$props?: any) {
    // Create a <div> wrapper, forward HTML attributes, and render children
    const el = document.createElement('div');
    if ($$props) {
      for (const [key, value] of Object.entries($$props)) {
        if (key === 'children' || key === '$$slots' || key === '$$events' || key === '$$legacy' || key.startsWith('$$')) continue;
        if (typeof value === 'string' || typeof value === 'number') {
          el.setAttribute(key, String(value));
        } else if (typeof value === 'boolean' && value) {
          el.setAttribute(key, '');
        }
      }
    }
    $$anchor.parentNode?.insertBefore(el, $$anchor);
    if ($$props?.children) {
      const childAnchor = document.createComment('');
      el.appendChild(childAnchor);
      $$props.children(childAnchor);
    }
  } as any;
  fn.$$render = (_r: any, _p: any, _b: any, slots: any) => slots?.default?.() || '';
  fn.render = () => ({ html: '<div></div>', head: '' });
  return fn;
}

// Mocks

vi.mock('$app/navigation', () => ({ goto: vi.fn() }));
vi.mock('$app/environment', () => ({ browser: true }));

let mockUrl = new URL('http://localhost/app/submit-model');
vi.mock('$app/stores', () => ({
  page: {
    subscribe(fn: (val: unknown) => void) {
      fn({
        url: mockUrl,
        params: {},
        route: { id: '/app/submit-model' },
        status: 200,
        error: null,
        data: {},
        form: null
      });
      return () => {};
    }
  }
}));

// Mock cn utility
vi.mock('$lib/utils', () => ({
  cn: (...args: any[]) => args.filter(Boolean).join(' ')
}));

// Mock submission store
const mockModelDraft = {
  make: '',
  model: '',
  yearIntroduced: null,
  yearDiscontinued: null,
  lengthOverall: null,
  lengthWaterline: null,
  beam: null,
  draft: null,
  displacement: null,
  ballast: null,
  hullType: '',
  hullMaterial: '',
  keelType: '',
  rigType: '',
  berths: null,
  cabins: null,
  heads: null,
  fuelCapacity: null,
  waterCapacity: null,
  designer: '',
  builder: '',
  buildQuality: '',
  unitsBuilt: null,
  sailboatDataUrl: '',
  wikipediaUrl: '',
  officialWebsite: '',
  historicalNotes: '',
  notes: ''
};

vi.mock('$lib/stores/submissionStore.svelte', () => ({
  submissionStore: {
    get modelDraft() { return mockModelDraft; },
    get modelImages() { return []; },
    get modelIsSubmitting() { return false; },
    get modelError() { return null; },
    get modelResult() { return null; },
    get modelValidationErrors() { return {}; },
    get editingModelId() { return null; },
    set modelImages(v: any) {},
    loadModelDraft: vi.fn(),
    saveModelDraft: vi.fn(),
    clearModelDraft: vi.fn(),
    addModelImages: vi.fn(),
    removeModelImage: vi.fn(),
    updateModelDraft: vi.fn(),
    submitBoatModel: vi.fn().mockResolvedValue({ success: true, entityId: 1, status: { status: 'Pending' } }),
    loadModelForEdit: vi.fn().mockResolvedValue(true),
    clearEditMode: vi.fn()
  }
}));

// Mock UI components – Svelte 5 needs callable constructor functions
// Wrapper components use passthrough to render children into the DOM
vi.mock('$lib/components/ui/card', () => ({
  Root: makePassthroughComponent(),
  Header: makePassthroughComponent(),
  Title: makePassthroughComponent(),
  Description: makePassthroughComponent(),
  Content: makePassthroughComponent(),
  Footer: makePassthroughComponent(),
  Action: makePassthroughComponent(),
  Card: makePassthroughComponent(),
  CardContent: makePassthroughComponent(),
  CardHeader: makePassthroughComponent(),
  CardTitle: makePassthroughComponent(),
  CardDescription: makePassthroughComponent(),
  CardFooter: makePassthroughComponent(),
  CardAction: makePassthroughComponent()
}));

vi.mock('$lib/components/ui/button', () => ({
  Root: makePassthroughComponent(),
  Button: makePassthroughComponent(),
  buttonVariants: () => ''
}));

vi.mock('$lib/components/ui/badge/badge.svelte', () => ({
  default: makePassthroughComponent()
}));

vi.mock('$lib/components/ui/accordion', () => ({
  Root: makePassthroughComponent(),
  Item: makePassthroughComponent(),
  Trigger: makePassthroughComponent(),
  Content: makePassthroughComponent(),
  Accordion: makePassthroughComponent(),
  AccordionContent: makePassthroughComponent(),
  AccordionItem: makePassthroughComponent(),
  AccordionTrigger: makePassthroughComponent()
}));

vi.mock('$lib/components/ui/alert-dialog', () => ({
  Root: makePassthroughComponent(),
  Content: makePassthroughComponent(),
  Header: makePassthroughComponent(),
  Title: makePassthroughComponent(),
  Description: makePassthroughComponent(),
  Footer: makePassthroughComponent(),
  Cancel: makePassthroughComponent(),
  Action: makePassthroughComponent(),
  Trigger: makePassthroughComponent(),
  Overlay: makePassthroughComponent(),
  Portal: makePassthroughComponent(),
  AlertDialog: makePassthroughComponent(),
  AlertDialogContent: makePassthroughComponent(),
  AlertDialogHeader: makePassthroughComponent(),
  AlertDialogTitle: makePassthroughComponent(),
  AlertDialogDescription: makePassthroughComponent(),
  AlertDialogFooter: makePassthroughComponent(),
  AlertDialogCancel: makePassthroughComponent(),
  AlertDialogAction: makePassthroughComponent(),
  AlertDialogTrigger: makePassthroughComponent(),
  AlertDialogOverlay: makePassthroughComponent(),
  AlertDialogPortal: makePassthroughComponent()
}));

// Mock child components
vi.mock('$lib/components/submissions/ImageUploader.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/components/submissions/SubmissionSuccess.svelte', () => ({
  default: makeMockComponent()
}));

vi.mock('$lib/services/apiService', () => ({
  apiService: {}
}));

// Helpers

async function renderSubmitModel() {
  mockUrl = new URL('http://localhost/app/submit-model');
  const Page = (await import('../../../routes/app/submit-model/+page.svelte')).default;
  const result = render(Page);
  await flushPromises();
  await tick();
  await flushPromises();
  await tick();
  return result;
}

// Tests

describe('Submit Model Page', () => {
  beforeEach(async () => {
    vi.clearAllMocks();
    mockUrl = new URL('http://localhost/app/submit-model');

    const { submissionStore } = await import('$lib/stores/submissionStore.svelte');
    vi.mocked(submissionStore.submitBoatModel).mockResolvedValue({ success: true, entityId: 1, status: { status: 'Pending' } } as any);
    vi.mocked(submissionStore.loadModelForEdit).mockResolvedValue(true as any);
  });

  // Rendering

  describe('rendering', () => {
    it('renders the page heading', { timeout: 30000 }, async () => {
      await renderSubmitModel();
      expect(screen.getByText('Submit a Boat Model')).toBeInTheDocument();
    });

    it('renders the page description', async () => {
      await renderSubmitModel();
      expect(screen.getByText(/Add detailed specifications/)).toBeInTheDocument();
    });

    it('renders primary identity card with Make and Model fields', async () => {
      await renderSubmitModel();
      expect(screen.getByText('Primary Identity')).toBeInTheDocument();
      expect(document.querySelector('#model-make')).toBeInTheDocument();
      expect(document.querySelector('#model-name')).toBeInTheDocument();
    });

    it('renders year introduced and year discontinued fields', async () => {
      await renderSubmitModel();
      expect(document.querySelector('#model-year-introduced')).toBeInTheDocument();
      expect(document.querySelector('#model-year-discontinued')).toBeInTheDocument();
    });

    it('renders the submit button', async () => {
      await renderSubmitModel();
      expect(screen.getByText('Submit Model')).toBeInTheDocument();
    });

    it('renders the clear form button', async () => {
      await renderSubmitModel();
      // "Clear Form" appears in the button and in the AlertDialog action
      const elements = screen.getAllByText('Clear Form');
      expect(elements.length).toBeGreaterThanOrEqual(1);
    });
  });

  // Accordion Sections

  describe('accordion sections', () => {
    it('renders dimensions section', async () => {
      await renderSubmitModel();
      expect(screen.getByText('Dimensions')).toBeInTheDocument();
    });

    it('renders hull & configuration section', async () => {
      await renderSubmitModel();
      expect(screen.getByText('Hull & Configuration')).toBeInTheDocument();
    });

    it('renders accommodations section', async () => {
      await renderSubmitModel();
      expect(screen.getByText('Accommodations & Capacities')).toBeInTheDocument();
    });

    it('renders designer & builder section', async () => {
      await renderSubmitModel();
      expect(screen.getByText('Designer & Builder')).toBeInTheDocument();
    });

    it('renders external references section', async () => {
      await renderSubmitModel();
      expect(screen.getByText('External References')).toBeInTheDocument();
    });

    it('renders notes section', async () => {
      await renderSubmitModel();
      expect(screen.getByText('Notes & History')).toBeInTheDocument();
    });
  });

  // Clear Dialog (AlertDialog)

  describe('clear dialog', () => {
    it('calls loadModelDraft on mount', async () => {
      const { submissionStore } = await import('$lib/stores/submissionStore.svelte');
      await renderSubmitModel();
      expect(submissionStore.loadModelDraft).toHaveBeenCalled();
    });
  });

  // Dark Mode

  describe('dark mode', () => {
    it('uses gradient background that works in dark mode', async () => {
      await renderSubmitModel();
      const container = document.querySelector('.bg-gradient-to-b');
      expect(container).toBeInTheDocument();
    });
  });
});
