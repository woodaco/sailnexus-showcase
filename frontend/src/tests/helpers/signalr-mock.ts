import { vi } from 'vitest';

/**
 * Creates a mock SignalR service matching the signalrService API.
 */
export function createMockSignalRService() {
  const eventHandlers = new Map<string, Array<(...args: unknown[]) => void>>();

  return {
    scraperConnection: null,
    notificationConnection: null,
    connectionStarted: false,
    isConnected: false,
    isReconnecting: false,
    start: vi.fn().mockResolvedValue(undefined),
    stop: vi.fn().mockResolvedValue(undefined),
    invoke: vi.fn().mockResolvedValue(undefined),
    reconnect: vi.fn().mockResolvedValue(undefined),
    refreshToken: vi.fn().mockResolvedValue(undefined),
    on: vi.fn((event: string, handler: (...args: unknown[]) => void) => {
      if (!eventHandlers.has(event)) eventHandlers.set(event, []);
      eventHandlers.get(event)!.push(handler);
    }),
    off: vi.fn((event: string, handler: (...args: unknown[]) => void) => {
      const handlers = eventHandlers.get(event);
      if (handlers) {
        const idx = handlers.indexOf(handler);
        if (idx !== -1) handlers.splice(idx, 1);
      }
    }),
    /** Test helper: simulate receiving a SignalR event */
    _simulateEvent: (event: string, ...args: unknown[]) => {
      const handlers = eventHandlers.get(event);
      if (handlers) handlers.forEach(h => h(...args));
    },
    _clearHandlers: () => eventHandlers.clear()
  };
}
