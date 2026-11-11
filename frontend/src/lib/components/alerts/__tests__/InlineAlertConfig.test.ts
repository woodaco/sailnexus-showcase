import { render, screen, fireEvent, waitFor } from '@testing-library/svelte';
import InlineAlertConfig from '../InlineAlertConfig.svelte';
import apiService, {
  AlertSubscriptionKind,
  type AlertSubscription
} from '$lib/services/apiService';

vi.mock('$lib/services/apiService', () => ({
  default: {
    pauseAlertSubscription: vi.fn(),
    resumeAlertSubscription: vi.fn()
  },
  AlertSubscriptionKind: {
    System: 'System',
    BoatWatch: 'BoatWatch',
    SavedSearchWatch: 'SavedSearchWatch',
    SimilarBoatWatch: 'SimilarBoatWatch',
    DealWatch: 'DealWatch',
    MarketWatch: 'MarketWatch',
    DreamBoatWatch: 'DreamBoatWatch'
  }
}));

function makeAlert(overrides: Partial<AlertSubscription> = {}): AlertSubscription {
  return {
    id: 42,
    kind: AlertSubscriptionKind.BoatWatch,
    kindLabel: 'Boat watch',
    name: 'Test watch',
    isActive: true,
    requiresProTier: false,
    pausedUntil: null,
    criteriaJson: '{}',
    matchCount: 0,
    createdAt: '2026-01-01T00:00:00Z',
    updatedAt: '2026-01-01T00:00:00Z',
    ...overrides
  };
}

const updatedAlert: AlertSubscription = makeAlert({ id: 42, pausedUntil: new Date(Date.now() + 3600_000).toISOString() });

describe('InlineAlertConfig', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  describe('pause vs resume dispatch', () => {
    it('calls pauseAlertSubscription (not resume) for an active alert with no pausedUntil', async () => {
      (apiService.pauseAlertSubscription as ReturnType<typeof vi.fn>).mockResolvedValue({
        success: true,
        data: updatedAlert
      });
      (apiService.resumeAlertSubscription as ReturnType<typeof vi.fn>).mockResolvedValue({
        success: true,
        data: updatedAlert
      });

      render(InlineAlertConfig, { props: { alert: makeAlert({ pausedUntil: null }) } });

      await fireEvent.click(screen.getByTestId('active-toggle'));

      expect(apiService.pauseAlertSubscription).toHaveBeenCalledTimes(1);
      expect(apiService.pauseAlertSubscription).toHaveBeenCalledWith(42);
      expect(apiService.resumeAlertSubscription).not.toHaveBeenCalled();
    });

    it('treats a past pausedUntil as active and calls pauseAlertSubscription', async () => {
      const past = new Date(Date.now() - 3600_000).toISOString();
      (apiService.pauseAlertSubscription as ReturnType<typeof vi.fn>).mockResolvedValue({
        success: true,
        data: makeAlert({ pausedUntil: null })
      });

      render(InlineAlertConfig, { props: { alert: makeAlert({ pausedUntil: past }) } });

      // A past pause is treated as active, so the toggle pauses.
      await fireEvent.click(screen.getByTestId('active-toggle'));

      expect(apiService.pauseAlertSubscription).toHaveBeenCalledWith(42);
      expect(apiService.resumeAlertSubscription).not.toHaveBeenCalled();
    });

    it('calls resumeAlertSubscription (not pause) for a paused alert with a future pausedUntil', async () => {
      const future = new Date(Date.now() + 3600_000).toISOString();
      (apiService.resumeAlertSubscription as ReturnType<typeof vi.fn>).mockResolvedValue({
        success: true,
        data: makeAlert({ pausedUntil: null })
      });
      (apiService.pauseAlertSubscription as ReturnType<typeof vi.fn>).mockResolvedValue({
        success: true,
        data: updatedAlert
      });

      render(InlineAlertConfig, { props: { alert: makeAlert({ pausedUntil: future }) } });

      await fireEvent.click(screen.getByTestId('active-toggle'));

      expect(apiService.resumeAlertSubscription).toHaveBeenCalledTimes(1);
      expect(apiService.resumeAlertSubscription).toHaveBeenCalledWith(42);
      expect(apiService.pauseAlertSubscription).not.toHaveBeenCalled();
    });
  });

  describe('onUpdate + Saved on success', () => {
    it('calls onUpdate with the response data and renders "Saved" when success && data', async () => {
      (apiService.pauseAlertSubscription as ReturnType<typeof vi.fn>).mockResolvedValue({
        success: true,
        data: updatedAlert
      });
      const onUpdate = vi.fn();

      render(InlineAlertConfig, {
        props: { alert: makeAlert({ pausedUntil: null }), onUpdate }
      });

      await fireEvent.click(screen.getByTestId('active-toggle'));

      await waitFor(() => expect(onUpdate).toHaveBeenCalledTimes(1));
      expect(onUpdate).toHaveBeenCalledWith(updatedAlert);
      expect(screen.getByText('Saved')).toBeInTheDocument();
    });

    it('does not call onUpdate when the response is not successful', async () => {
      (apiService.pauseAlertSubscription as ReturnType<typeof vi.fn>).mockResolvedValue({
        success: false,
        error: 'boom'
      });
      const onUpdate = vi.fn();

      render(InlineAlertConfig, {
        props: { alert: makeAlert({ pausedUntil: null }), onUpdate }
      });

      await fireEvent.click(screen.getByTestId('active-toggle'));

      // Give the microtask chain a chance to settle before asserting.
      await waitFor(() =>
        expect(apiService.pauseAlertSubscription).toHaveBeenCalledTimes(1)
      );
      expect(onUpdate).not.toHaveBeenCalled();
      expect(screen.queryByText('Saved')).not.toBeInTheDocument();
    });
  });

  describe('in-flight disabled state', () => {
    it('disables the toggle while the API call is in flight and re-enables after', async () => {
      let release!: (value: { success: boolean; data: AlertSubscription }) => void;
      const inFlight = new Promise<{ success: boolean; data: AlertSubscription }>(
        (resolve) => {
          release = resolve;
        }
      );
      (apiService.pauseAlertSubscription as ReturnType<typeof vi.fn>).mockReturnValue(inFlight);

      render(InlineAlertConfig, {
        props: { alert: makeAlert({ pausedUntil: null }) }
      });
      const toggle = screen.getByTestId('active-toggle') as HTMLButtonElement;

      fireEvent.click(toggle);

      // While the promise is pending the toggle is disabled.
      await waitFor(() => expect(toggle).toBeDisabled());

      release({ success: true, data: updatedAlert });
      await waitFor(() => expect(toggle).not.toBeDisabled());
    });
  });
});
