import { notifications } from '../toastStore.svelte';

let uuidCounter = 0;

vi.mock('uuid', () => ({
  v4: () => `test-uuid-${++uuidCounter}`
}));

describe('notificationsStore', () => {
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

  // Helper to create unique notification content per test to avoid dedup collisions
  let uniqueCounter = 0;
  function unique(prefix: string) {
    return `${prefix}-${++uniqueCounter}`;
  }

  describe('initial state', () => {
    it('starts with an empty notifications list', () => {
      expect(notifications.all).toEqual([]);
    });
  });

  describe('add()', () => {
    it('adds a notification to the list', () => {
      const title = unique('Hello');
      notifications.add({ type: 'info', title, message: 'World' });
      expect(notifications.all).toHaveLength(1);
    });

    it('generates a unique id for each notification', () => {
      notifications.add({ type: 'info', title: unique('First'), message: 'msg' });
      notifications.add({ type: 'success', title: unique('Second'), message: 'msg' });
      const ids = notifications.all.map(n => n.id);
      expect(ids[0]).not.toBe(ids[1]);
    });

    it('uses a uuid-based id', () => {
      notifications.add({ type: 'info', title: unique('Test'), message: 'msg' });
      expect(notifications.all[0].id).toMatch(/^test-uuid-/);
    });

    it('defaults duration to 5000ms when not specified', () => {
      notifications.add({ type: 'info', title: unique('Default'), message: 'msg' });
      expect(notifications.all[0].duration).toBe(5000);
    });

    it('preserves explicitly set duration', () => {
      notifications.add({ type: 'info', title: unique('Custom'), message: 'msg', duration: 10000 });
      expect(notifications.all[0].duration).toBe(10000);
    });

    it('preserves notification type', () => {
      notifications.add({ type: 'error', title: unique('Err'), message: 'msg' });
      expect(notifications.all[0].type).toBe('error');
    });

    it('preserves title and message', () => {
      const title = unique('WarnTitle');
      notifications.add({ type: 'warning', title, message: 'Warn Message' });
      expect(notifications.all[0].title).toBe(title);
      expect(notifications.all[0].message).toBe('Warn Message');
    });

    it('preserves action if provided', () => {
      const handler = vi.fn();
      notifications.add({
        type: 'info',
        title: unique('Action'),
        message: 'msg',
        action: { label: 'Undo', handler }
      });
      expect(notifications.all[0].action).toEqual({ label: 'Undo', handler });
    });

    it('appends new notifications to the end of the list', () => {
      const title1 = unique('First');
      const title2 = unique('Second');
      notifications.add({ type: 'info', title: title1, message: '1' });
      notifications.add({ type: 'success', title: title2, message: '2' });
      expect(notifications.all[0].title).toBe(title1);
      expect(notifications.all[1].title).toBe(title2);
    });
  });

  describe('auto-remove after duration', () => {
    it('removes notification after its duration expires', () => {
      notifications.add({ type: 'info', title: unique('Ephemeral'), message: 'msg', duration: 3000 });
      expect(notifications.all).toHaveLength(1);

      vi.advanceTimersByTime(3000);
      expect(notifications.all).toHaveLength(0);
    });

    it('removes notification after default 5000ms duration', () => {
      notifications.add({ type: 'info', title: unique('DefaultDur'), message: 'msg' });
      expect(notifications.all).toHaveLength(1);

      vi.advanceTimersByTime(4999);
      expect(notifications.all).toHaveLength(1);

      vi.advanceTimersByTime(1);
      expect(notifications.all).toHaveLength(0);
    });

    it('does not auto-remove sticky notifications (duration 0)', () => {
      notifications.add({ type: 'error', title: unique('Sticky'), message: 'msg', duration: 0 });
      expect(notifications.all).toHaveLength(1);

      vi.advanceTimersByTime(60000);
      expect(notifications.all).toHaveLength(1);
    });
  });

  describe('remove()', () => {
    it('removes a notification by id', () => {
      notifications.add({ type: 'info', title: unique('ToRemove'), message: 'msg', duration: 0 });
      const id = notifications.all[0].id;
      notifications.remove(id);
      expect(notifications.all).toHaveLength(0);
    });

    it('does not affect other notifications when removing one', () => {
      const keepTitle = unique('Keep');
      const removeTitle = unique('Remove');
      notifications.add({ type: 'info', title: keepTitle, message: 'msg', duration: 0 });
      notifications.add({ type: 'error', title: removeTitle, message: 'msg', duration: 0 });
      const removeId = notifications.all.find(n => n.title === removeTitle)!.id;

      notifications.remove(removeId);
      expect(notifications.all).toHaveLength(1);
      expect(notifications.all[0].title).toBe(keepTitle);
    });

    it('does nothing when removing a non-existent id', () => {
      notifications.add({ type: 'info', title: unique('Stays'), message: 'msg', duration: 0 });
      notifications.remove('non-existent-id');
      expect(notifications.all).toHaveLength(1);
    });
  });

  describe('clear()', () => {
    it('removes all notifications', () => {
      notifications.add({ type: 'info', title: unique('A'), message: '1', duration: 0 });
      notifications.add({ type: 'error', title: unique('B'), message: '2', duration: 0 });
      notifications.add({ type: 'warning', title: unique('C'), message: '3', duration: 0 });

      notifications.clear();
      expect(notifications.all).toEqual([]);
    });

    it('works when there are no notifications', () => {
      notifications.clear();
      expect(notifications.all).toEqual([]);
    });
  });

  describe('duplicate detection', () => {
    it('prevents adding duplicate notifications within the dedup window', () => {
      const title = unique('Duplicate');
      notifications.add({ type: 'error', title, message: 'Same message' });
      notifications.add({ type: 'error', title, message: 'Same message' });
      expect(notifications.all).toHaveLength(1);
    });

    it('allows same notification after dedup window expires', () => {
      const title = unique('Repeat');
      notifications.add({ type: 'error', title, message: 'msg', duration: 0 });
      // Advance past the 3-second dedup window
      vi.advanceTimersByTime(3100);
      notifications.add({ type: 'error', title, message: 'msg', duration: 0 });
      expect(notifications.all).toHaveLength(2);
    });

    it('allows notifications with different types but same title/message', () => {
      const title = unique('Title');
      notifications.add({ type: 'info', title, message: 'msg' });
      notifications.add({ type: 'error', title, message: 'msg' });
      expect(notifications.all).toHaveLength(2);
    });

    it('allows notifications with same type but different title', () => {
      notifications.add({ type: 'info', title: unique('Alpha'), message: 'msg' });
      notifications.add({ type: 'info', title: unique('Beta'), message: 'msg' });
      expect(notifications.all).toHaveLength(2);
    });

    it('allows notifications with same type and title but different message', () => {
      const title = unique('Same');
      notifications.add({ type: 'info', title, message: unique('MessageA') });
      notifications.add({ type: 'info', title, message: unique('MessageB') });
      expect(notifications.all).toHaveLength(2);
    });
  });
});
