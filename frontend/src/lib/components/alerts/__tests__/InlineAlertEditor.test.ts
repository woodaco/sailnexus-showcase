import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import InlineAlertEditor from '../InlineAlertEditor.svelte';
import apiService, {
  AlertSubscriptionKind,
  type AlertSubscription,
  type UpdateAlertSubscriptionRequest
} from '$lib/services/apiService';

vi.mock('$lib/services/apiService', () => ({
  default: {
    updateAlertSubscription: vi.fn(),
    deleteAlertSubscription: vi.fn()
  },
  AlertSubscriptionKind: {
    System: 'System',
    BoatWatch: 'BoatWatch',
    SavedSearchWatch: 'SavedSearchWatch',
    SimilarBoatWatch: 'SimilarBoatWatch',
    DealWatch: 'DealWatch',
    MarketWatch: 'MarketWatch',
    DreamBoatWatch: 'DreamBoatWatch'
  },
  // The component's $effect calls parseCriteria(alert) to seed the criteria draft.
  parseCriteria: (subscription: { criteriaJson: string }) => {
    try {
      return JSON.parse(subscription.criteriaJson);
    } catch {
      return null;
    }
  }
}));

function makeAlert(overrides: Partial<AlertSubscription> = {}): AlertSubscription {
  return {
    id: 7,
    kind: AlertSubscriptionKind.BoatWatch,
    kindLabel: 'Boat watch',
    name: 'Bay watch',
    description: 'Watch the Bay market',
    isActive: true,
    requiresProTier: false,
    pausedUntil: null,
    criteriaJson: '{"mode":"default"}',
    matchCount: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    ...overrides
  };
}

describe('InlineAlertEditor', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  describe('initial render', () => {
    it('renders the alert name and description fields and pre-fills them', async () => {
      render(InlineAlertEditor, { props: { alert: makeAlert() } });

      const nameInput = screen.getByTestId('edit-name') as HTMLInputElement;
      expect(nameInput).toHaveValue('Bay watch');

      const descInput = screen.getByTestId('edit-notes') as HTMLTextAreaElement;
      expect(descInput).toHaveValue('Watch the Bay market');
    });

    it('renders Cancel and Save buttons', () => {
      render(InlineAlertEditor, { props: { alert: makeAlert() } });

      expect(screen.getByTestId('edit-cancel')).toHaveTextContent('Cancel');
      expect(screen.getByTestId('edit-save')).toHaveTextContent('Save Changes');
    });
  });

  describe('save', () => {
    it('calls onSave with the name change', async () => {
      const onSave = vi.fn().mockResolvedValue(undefined);
      const onCancel = vi.fn();

      render(InlineAlertEditor, { props: { alert: makeAlert(), onSave, onCancel } });

      const nameInput = screen.getByTestId('edit-name') as HTMLInputElement;
      fireEvent.input(nameInput, { target: { value: 'Bay watch v2' } });

      fireEvent.click(screen.getByTestId('edit-save'));

      await waitFor(() => expect(onSave).toHaveBeenCalledTimes(1));
      // The criteria editor may add a `criteria` key as a side effect of mounting;
      // assert on the field we intentionally changed.
      expect(onSave).toHaveBeenCalledWith(7, expect.objectContaining({ name: 'Bay watch v2' }));
      expect(onCancel).toHaveBeenCalledTimes(1);
    });

    it('calls onSave with the description change', async () => {
      const onSave = vi.fn().mockResolvedValue(undefined);
      const onCancel = vi.fn();

      render(InlineAlertEditor, { props: { alert: makeAlert(), onSave, onCancel } });

      const descInput = screen.getByTestId('edit-notes') as HTMLTextAreaElement;
      fireEvent.input(descInput, { target: { value: 'Updated description' } });

      fireEvent.click(screen.getByTestId('edit-save'));

      await waitFor(() => expect(onSave).toHaveBeenCalledTimes(1));
      expect(onSave).toHaveBeenCalledWith(7, expect.objectContaining({ description: 'Updated description' }));
    });

    it('calls onSave with both name and description changes', async () => {
      const onSave = vi.fn().mockResolvedValue(undefined);
      const onCancel = vi.fn();

      render(InlineAlertEditor, { props: { alert: makeAlert(), onSave, onCancel } });

      const nameInput = screen.getByTestId('edit-name') as HTMLInputElement;
      const descInput = screen.getByTestId('edit-notes') as HTMLTextAreaElement;
      fireEvent.input(nameInput, { target: { value: 'New name' } });
      fireEvent.input(descInput, { target: { value: 'New desc' } });

      fireEvent.click(screen.getByTestId('edit-save'));

      await waitFor(() => expect(onSave).toHaveBeenCalledTimes(1));
      expect(onSave).toHaveBeenCalledWith(
        7,
        expect.objectContaining({ name: 'New name', description: 'New desc' })
      );
    });

    it('does not call onSave when nothing has changed (System alert, no criteria editor)', async () => {
      const onSave = vi.fn();
      const onCancel = vi.fn();
      // System alerts skip the criteria editor entirely, so criteriaDraft stays
      // as {} and the JSON round-trip matches — no spurious `criteria` key.
      const systemAlert = makeAlert({
        kind: AlertSubscriptionKind.System,
        criteriaJson: '{}'
      });

      render(InlineAlertEditor, { props: { alert: systemAlert, onSave, onCancel } });

      fireEvent.click(screen.getByTestId('edit-save'));

      expect(onSave).not.toHaveBeenCalled();
      expect(onCancel).toHaveBeenCalledTimes(1);
    });

    it('shows the error banner and keeps Save enabled when onSave rejects', async () => {
      const onSave = vi.fn().mockRejectedValue(new Error('Server exploded'));
      const onCancel = vi.fn();

      render(InlineAlertEditor, { props: { alert: makeAlert(), onSave, onCancel } });

      const nameInput = screen.getByTestId('edit-name') as HTMLInputElement;
      fireEvent.input(nameInput, { target: { value: 'changed' } });

      const saveBtn = screen.getByTestId('edit-save');
      fireEvent.click(saveBtn);

      await waitFor(() => expect(screen.getByText('Server exploded')).toBeInTheDocument());
      expect(saveBtn).not.toBeDisabled();
      expect(onCancel).not.toHaveBeenCalled();
    });

    it('shows Saving... and disables Save during the API call', async () => {
      let release!: () => void;
      const inFlight = new Promise<void>((resolve) => {
        release = resolve;
      });
      const onSave = vi.fn().mockReturnValue(inFlight);
      const onCancel = vi.fn();

      render(InlineAlertEditor, { props: { alert: makeAlert(), onSave, onCancel } });

      const nameInput = screen.getByTestId('edit-name') as HTMLInputElement;
      fireEvent.input(nameInput, { target: { value: 'changed' } });

      const saveBtn = screen.getByTestId('edit-save');
      fireEvent.click(saveBtn);

      await waitFor(() => expect(saveBtn).toBeDisabled());
      expect(saveBtn).toHaveTextContent('Saving...');

      release();
      await waitFor(() => expect(saveBtn).not.toBeDisabled());
    });
  });

  describe('per-kind criteria editor', () => {
    it.each([
      [AlertSubscriptionKind.DealWatch, /Minimum deal score/],
      [AlertSubscriptionKind.BoatWatch, /Basis price/]
    ] as const)('renders the %s criteria editor', async (kind, label) => {
      const criteriaJson =
        kind === AlertSubscriptionKind.DealWatch
          ? JSON.stringify({ minDealScore: 75, marketPosition: 'any' })
          : '{"mode":"default"}';
      render(InlineAlertEditor, { props: { alert: makeAlert({ kind, criteriaJson }) } });

      await waitFor(() => expect(screen.getByText(label)).toBeInTheDocument());
    });

    it('includes the criteria section when kind is not System', () => {
      render(InlineAlertEditor, { props: { alert: makeAlert({ kind: AlertSubscriptionKind.DealWatch }) } });

      expect(screen.getByTestId('edit-criteria')).toBeInTheDocument();
    });

    it('omits the criteria section for System alerts', () => {
      render(InlineAlertEditor, { props: { alert: makeAlert({ kind: AlertSubscriptionKind.System }) } });

      expect(screen.queryByTestId('edit-criteria')).not.toBeInTheDocument();
    });
  });
});
