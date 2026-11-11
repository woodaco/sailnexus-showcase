<script lang="ts">
  // "Why are you dismissing this?" modal for the Recommendations + Insights
  // tabs. Submits free-text reason + structured category so analytics can
  // later answer "what kinds of signals do admins ignore?" without parsing
  // free-form text.

  type Category =
    | 'Unspecified'
    | 'StillRelevant'
    | 'NotApplicable'
    | 'AlreadyHandled'
    | 'NeedMoreData'
    | 'Other';

  interface Props {
    open: boolean;
    /** Human-readable target (e.g. `recommendation "Underperforming rule"`). */
    target: string;
    /** Defaults to "Recommendation" or "Insight" based on caller context. */
    kindLabel: string;
    onConfirm: (reason: string, category: Category) => void | Promise<void>;
    onCancel: () => void;
  }

  const { open, target, kindLabel, onConfirm, onCancel }: Props = $props();

  // Initialize empty + populate via $effect to dodge state_referenced_locally.
  let reason = $state<string>('');
  let category = $state<Category>('Unspecified');
  let submitting = $state(false);

  $effect(() => {
    if (open) {
      reason = '';
      category = 'Unspecified';
      submitting = false;
    }
  });

  async function confirm() {
    const trimmed = reason.trim();
    if (!trimmed) return;
    submitting = true;
    try {
      await onConfirm(trimmed, category);
    } finally {
      submitting = false;
    }
  }

  function handleBackdropClick(e: MouseEvent) {
    if (e.target === e.currentTarget && !submitting) onCancel();
  }

  function handleKeydown(e: KeyboardEvent) {
    if (e.key === 'Escape' && !submitting) onCancel();
  }
</script>

{#if open}
  <div
    class="modal-backdrop"
    role="presentation"
    onclick={handleBackdropClick}
    onkeydown={handleKeydown}
  >
    <div class="modal" role="dialog" aria-modal="true" aria-labelledby="rd-modal-title">
      <header>
        <h3 id="rd-modal-title">Dismiss {kindLabel}</h3>
        <button type="button" class="modal-close" onclick={onCancel} disabled={submitting} aria-label="Close">×</button>
      </header>
      <p class="modal-context">Why are you dismissing {target}?</p>

      <div class="form-grid">
        <label>
          Category
          <select bind:value={category} disabled={submitting}>
            <option value="Unspecified">— Select a reason —</option>
            <option value="StillRelevant">Still relevant, but I'm aware</option>
            <option value="NotApplicable">Not applicable here</option>
            <option value="AlreadyHandled">Already handled elsewhere</option>
            <option value="NeedMoreData">Need more data first</option>
            <option value="Other">Other (see notes)</option>
          </select>
        </label>

        <label>
          Notes <span class="required">*</span>
          <textarea
            rows="4"
            bind:value={reason}
            placeholder="One-line explanation. Persisted with the dismissal so the next admin (and you) know why."
            disabled={submitting}
          ></textarea>
        </label>
      </div>

      <footer>
        <button type="button" class="btn btn-ghost" onclick={onCancel} disabled={submitting}>Cancel</button>
        <button
          type="button"
          class="btn btn-warning"
          onclick={confirm}
          disabled={submitting || reason.trim().length === 0}
        >
          {submitting ? 'Dismissing…' : `Dismiss ${kindLabel}`}
        </button>
      </footer>
    </div>
  </div>
{/if}

<style>
  .modal-backdrop {
    position: fixed; inset: 0; background: rgba(15, 23, 42, 0.6);
    display: flex; align-items: center; justify-content: center; z-index: 1000;
    padding: 1rem;
  }
  .modal {
    background: white; border-radius: 12px; padding: 1.25rem 1.5rem;
    width: 100%; max-width: 560px; box-shadow: 0 12px 30px rgba(15, 23, 42, 0.2);
  }
  header {
    display: flex; justify-content: space-between; align-items: center;
    margin-bottom: 0.25rem;
  }
  header h3 { margin: 0; color: #1a365d; font-size: 1.05rem; }
  .modal-close {
    background: none; border: none; font-size: 1.5rem;
    cursor: pointer; color: #6b7280; line-height: 1;
  }
  .modal-close:disabled { opacity: 0.4; cursor: not-allowed; }
  .modal-context { margin: 0 0 1rem 0; color: #4b5563; font-size: 0.9rem; }
  .form-grid { display: flex; flex-direction: column; gap: 0.75rem; }
  .form-grid label {
    display: flex; flex-direction: column; gap: 0.25rem;
    font-size: 0.85rem; color: #374151; font-weight: 500;
  }
  .form-grid select, .form-grid textarea {
    padding: 0.5rem 0.6rem; border: 1px solid #e2e8f0; border-radius: 4px;
    font-family: inherit; font-size: 0.85rem;
  }
  .form-grid textarea { resize: vertical; }
  .required { color: #b91c1c; font-weight: 700; }
  footer { display: flex; justify-content: flex-end; gap: 0.5rem; margin-top: 1.25rem; }
  .btn { padding: 0.5rem 1rem; border-radius: 6px; border: none; cursor: pointer; font-size: 0.9rem; }
  .btn:disabled { opacity: 0.5; cursor: not-allowed; }
  .btn-warning { background: #f59e0b; color: white; }
  .btn-warning:hover:not(:disabled) { background: #d97706; }
  .btn-ghost { background: transparent; color: #6b7280; border: 1px solid #e5e7eb; }
  .btn-ghost:hover:not(:disabled) { background: #f3f4f6; }
</style>
