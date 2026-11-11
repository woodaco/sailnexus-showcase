import { notifications } from '../toastStore.svelte';
import { toastStore } from '../toastStore.svelte';

let uuidCounter = 0;

vi.mock('uuid', () => ({
  v4: () => `toast-uuid-${++uuidCounter}`
}));

describe('toastStore', () => {
  // Helper to create unique notification content per test to avoid dedup collisions
  let uniqueCounter = 0;
  function unique(prefix: string) {
    return `${prefix}-${++uniqueCounter}`;
  }

  beforeEach(() => {
    vi.useFakeTimers();
    uuidCounter = 0;
    notifications.clear();
    // Advance past any lingering dedup windows from previous tests
    vi.advanceTimersByTime(4000);
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  describe('success()', () => {
    it('adds a success notification', () => {
      const title = unique('Done');
      toastStore.success(title, 'Operation completed');
      expect(notifications.all).toHaveLength(1);
      expect(notifications.all[0].type).toBe('success');
      expect(notifications.all[0].title).toBe(title);
      expect(notifications.all[0].message).toBe('Operation completed');
    });

    it('uses default duration of 5000ms', () => {
      toastStore.success(unique('Done'), 'msg');
      expect(notifications.all[0].duration).toBe(5000);
    });
  });

  describe('error()', () => {
    it('adds an error notification', () => {
      const title = unique('Failed');
      toastStore.error(title, 'Something went wrong');
      expect(notifications.all).toHaveLength(1);
      expect(notifications.all[0].type).toBe('error');
      expect(notifications.all[0].title).toBe(title);
      expect(notifications.all[0].message).toBe('Something went wrong');
    });

    it('defaults to 8000ms duration', () => {
      toastStore.error(unique('Err'), 'msg');
      expect(notifications.all[0].duration).toBe(8000);
    });

    it('allows custom duration override', () => {
      toastStore.error(unique('Err'), 'msg', { duration: 3000 });
      expect(notifications.all[0].duration).toBe(3000);
    });
  });

  describe('warning()', () => {
    it('adds a warning notification', () => {
      const title = unique('Watch');
      toastStore.warning(title, 'Potential issue');
      expect(notifications.all).toHaveLength(1);
      expect(notifications.all[0].type).toBe('warning');
      expect(notifications.all[0].title).toBe(title);
      expect(notifications.all[0].message).toBe('Potential issue');
    });

    it('defaults to 6000ms duration', () => {
      toastStore.warning(unique('Warn'), 'msg');
      expect(notifications.all[0].duration).toBe(6000);
    });

    it('allows custom duration override (clamped to 3000ms minimum)', () => {
      toastStore.warning(unique('Warn'), 'msg', { duration: 2000 });
      expect(notifications.all[0].duration).toBe(3000); // min 3000ms enforced by store
    });
  });

  describe('info()', () => {
    it('adds an info notification', () => {
      const title = unique('FYI');
      toastStore.info(title, 'Helpful tip');
      expect(notifications.all).toHaveLength(1);
      expect(notifications.all[0].type).toBe('info');
      expect(notifications.all[0].title).toBe(title);
      expect(notifications.all[0].message).toBe('Helpful tip');
    });

    it('uses default duration of 5000ms', () => {
      toastStore.info(unique('Info'), 'msg');
      expect(notifications.all[0].duration).toBe(5000);
    });
  });

  describe('boat()', () => {
    it('adds a boat notification', () => {
      const title = unique('NewListing');
      toastStore.boat(title, 'A new boat was found');
      expect(notifications.all).toHaveLength(1);
      expect(notifications.all[0].type).toBe('boat');
      expect(notifications.all[0].title).toBe(title);
      expect(notifications.all[0].message).toBe('A new boat was found');
    });

    it('uses default duration of 5000ms', () => {
      toastStore.boat(unique('Boat'), 'msg');
      expect(notifications.all[0].duration).toBe(5000);
    });
  });

  describe('custom options', () => {
    it('passes custom action to notification', () => {
      const handler = vi.fn();
      toastStore.success(unique('Action'), 'Click me', {
        action: { label: 'Undo', handler }
      });
      expect(notifications.all[0].action).toEqual({ label: 'Undo', handler });
    });

    it('allows sticky toasts with duration 0', () => {
      toastStore.info(unique('Sticky'), 'Stays forever', { duration: 0 });
      expect(notifications.all[0].duration).toBe(0);

      vi.advanceTimersByTime(60000);
      expect(notifications.all).toHaveLength(1);
    });

    it('error custom options override the 8000ms default', () => {
      toastStore.error(unique('ErrOverride'), 'msg', { duration: 15000 });
      expect(notifications.all[0].duration).toBe(15000);
    });

    it('warning custom options override the 6000ms default (clamped to 3000ms minimum)', () => {
      toastStore.warning(unique('WarnOverride'), 'msg', { duration: 1000 });
      expect(notifications.all[0].duration).toBe(3000); // min 3000ms enforced by store
    });
  });

  describe('clear()', () => {
    it('removes all toasts by clearing notifications', () => {
      toastStore.success(unique('A'), '1');
      toastStore.error(unique('B'), '2');
      toastStore.info(unique('C'), '3');

      toastStore.clear();
      expect(notifications.all).toEqual([]);
    });
  });

  describe('remove()', () => {
    it('removes a specific toast by id', () => {
      const keepTitle = unique('Keep');
      const removeTitle = unique('Remove');
      toastStore.success(keepTitle, 'stays', { duration: 0 });
      toastStore.error(removeTitle, 'goes away', { duration: 0 });

      const removeId = notifications.all.find(n => n.title === removeTitle)!.id;
      toastStore.remove(removeId);

      expect(notifications.all).toHaveLength(1);
      expect(notifications.all[0].title).toBe(keepTitle);
    });
  });
});
