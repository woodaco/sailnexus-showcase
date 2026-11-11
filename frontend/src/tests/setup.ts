import '@testing-library/jest-dom/vitest';
import { cleanup } from '@testing-library/svelte';
import { afterEach, vi } from 'vitest';

// localStorage mock with spy-able methods
const createStorageMock = () => {
  let store: Record<string, string> = {};
  return {
    getItem: vi.fn((key: string) => store[key] ?? null),
    setItem: vi.fn((key: string, value: string) => { store[key] = value; }),
    removeItem: vi.fn((key: string) => { delete store[key]; }),
    clear: vi.fn(() => { store = {}; }),
    get length() { return Object.keys(store).length; },
    key: vi.fn((index: number) => Object.keys(store)[index] ?? null),
  };
};

const localStorageMock = createStorageMock();
const sessionStorageMock = createStorageMock();

Object.defineProperty(globalThis, 'localStorage', { value: localStorageMock, writable: true });
Object.defineProperty(globalThis, 'sessionStorage', { value: sessionStorageMock, writable: true });

// Mock matchMedia (used by mode-watcher and responsive components)
Object.defineProperty(globalThis, 'matchMedia', {
  writable: true,
  value: vi.fn().mockImplementation((query: string) => ({
    matches: false,
    media: query,
    onchange: null,
    addListener: vi.fn(),
    removeListener: vi.fn(),
    addEventListener: vi.fn(),
    removeEventListener: vi.fn(),
    dispatchEvent: vi.fn(),
  })),
});

// Mock IntersectionObserver (used by lazy-loading components)
class MockIntersectionObserver {
  observe = vi.fn();
  unobserve = vi.fn();
  disconnect = vi.fn();
  constructor() {}
}
Object.defineProperty(globalThis, 'IntersectionObserver', {
  value: MockIntersectionObserver,
});

// Mock ResizeObserver (used by charts/layout)
class MockResizeObserver {
  observe = vi.fn();
  unobserve = vi.fn();
  disconnect = vi.fn();
  constructor() {}
}
Object.defineProperty(globalThis, 'ResizeObserver', {
  value: MockResizeObserver,
});

// Mock the Web Animations API (element.animate / getAnimations). Svelte's built-in
// transitions (in:slide, crossfade, …) call element.animate(...) on mount under
// happy-dom, which has no WAAPI, so any component using a Svelte transition crashes
// with "element.animate is not a function". Svelte's runtime only reads playState
// (drives its per-frame tick loop), currentTime, and cancel(), so we return a
// finished animation object. playState 'finished' makes Svelte's rAF loop stop on
// the first frame, so tests never wait on a real animation.
//
// `ElementProto` is typed `any` (matching the per-test polyfills in
// src/tests/routes/*) because the mock object doesn't satisfy the full DOM
// `Animation` interface — svelte-check would otherwise reject the assignment.
const ElementProto: any = globalThis.Element?.prototype;
if (ElementProto && typeof ElementProto.animate !== 'function') {
  ElementProto.animate = function (this: Element) {
    let anim: any;
    anim = {
      playState: 'finished',
      currentTime: 0,
      effect: null,
      onfinish: null,
      oncancel: null,
      onremove: null,
      finished: Promise.resolve(),
      id: 0,
      timing: null,
      commitStyles() {},
      replaceState() {},
      updateTiming() {},
      persist() {},
      cancel() {
        anim.effect = null;
        // Null the handler so a late cancel() can't re-fire it.
        anim.onfinish = () => {};
      },
      pause() {},
      play() {},
      finish() {},
      reverse() {},
    };
    return anim;
  };
}
if (ElementProto && typeof ElementProto.getAnimations !== 'function') {
  ElementProto.getAnimations = function (this: Element) {
    return [];
  };
}

// Mock HTMLCanvasElement.getContext so Chart.js doesn't fail in happy-dom.
// happy-dom's CanvasRenderingContext2D is incomplete; we provide a minimal
// mock that satisfies the methods Chart.js actually calls at runtime.
const canvasContextMock: Record<string, ReturnType<typeof vi.fn>> = {
  fillRect: vi.fn(),
  clearRect: vi.fn(),
  getImageData: vi.fn(() => ({ data: new Uint8ClampedArray(4) })),
  putImageData: vi.fn(),
  drawImage: vi.fn(),
  save: vi.fn(),
  restore: vi.fn(),
  fillText: vi.fn(),
  measureText: vi.fn(() => ({ width: 0 })),
  beginPath: vi.fn(),
  moveTo: vi.fn(),
  lineTo: vi.fn(),
  closePath: vi.fn(),
  stroke: vi.fn(),
  fill: vi.fn(),
  arc: vi.fn(),
  rect: vi.fn(),
  clip: vi.fn(),
  transform: vi.fn(),
  rotate: vi.fn(),
  scale: vi.fn(),
  translate: vi.fn(),
  setLineDash: vi.fn(),
  getLineDash: vi.fn(() => []),
};

if (!globalThis.HTMLCanvasElement) {
  class MockHTMLCanvasElement extends HTMLElement {}
  Object.defineProperty(globalThis, 'HTMLCanvasElement', {
    value: MockHTMLCanvasElement,
    writable: true,
    configurable: true,
  });
}
const origGetContext = globalThis.HTMLCanvasElement.prototype.getContext;
globalThis.HTMLCanvasElement.prototype.getContext = function (this: HTMLCanvasElement, type: string) {
  if (type === '2d') return canvasContextMock as any;
  return origGetContext?.call(this, type);
} as any;

// Mock crypto.randomUUID if not available
if (!globalThis.crypto?.randomUUID) {
  const cryptoMock = {
    ...globalThis.crypto,
    randomUUID: () => `${Math.random().toString(36).substring(2)}-${Date.now().toString(36)}`,
  };
  Object.defineProperty(globalThis, 'crypto', { value: cryptoMock, writable: true });
}

afterEach(() => {
  cleanup();
  localStorageMock.clear();
  sessionStorageMock.clear();
  vi.clearAllMocks();
});
