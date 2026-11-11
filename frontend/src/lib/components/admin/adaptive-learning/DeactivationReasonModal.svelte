<script lang="ts">
  // Modal for capturing deactivation reason + category.
  // Replaces window.prompt() across RulesTab + the rule detail page so
  // operators give consistent, structured input that the optimizer's
  // orphan/superseded heuristics can later consume.

  type Category =
    | 'Manual'
    | 'PoorPerformance'
    | 'Superseded'
    | 'Obsolete';

  interface Props {
    open: boolean;
    /** Plain-English label of what's being deactivated — "this rule",
     * "3 selected rules" — used in the modal title + confirm button. */
    target: string;
    /** Defaults the reason textarea on open. Useful when bulk-deactivating. */
    defaultReason?: string;
    onConfirm: (reason: string, category: Category) => void | Promise<void>;
    onCancel: () => void;
  }

  const { open, target, defaultReason = '', onConfirm, onCancel }: Props = $props();

  // Initialize empty + populate from the prop inside an effect. Using the
  // prop directly as the $state initializer would only capture its first
  // value (Svelte's state_referenced_locally lint) and miss subsequent
  // updates from the parent.
  let reason = $state<string>('');
  let category = $state<Category>('Manual');
  let submitting = $state(false);

  // Reset state every time the modal opens so old reason text doesn't
  // leak across deactivations.
  $effect(() => {
    if (open) {
      reason = defaultReason;
      category = 'Manual';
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
    <div class="modal" role="dialog" aria-modal="true" aria-labelledby="dr-modal-title" data-testid="deactivation-modal">
      <header>
        <h3 id="dr-modal-title">Deactivate {target}</h3>
        <button type="button" class="modal-close" onclick={onCancel} disabled={submitting} aria-label="Close">×</button>
      </header>

      <div class="form-grid">
        <label>
          Category
          <select bind:value={category} disabled={submitting} data-testid="deactivation-category">
            <option value="Manual">Manual — operator decision</option>
            <option value="PoorPerformance">Poor performance — success rate too low</option>
            <option value="Superseded">Superseded — replaced by a newer rule</option>
            <option value="Obsolete">Obsolete — field/domain no longer relevant</option>
          </select>
        </label>

        <label>
          Reason <span class="required">*</span>
          <textarea
            rows="4"
            data-testid="deactivation-reason"
            bind:value={reason}
            placeholder="Explain why this rule is being deactivated. Visible in the deactivation banner and the rule audit log."
            disabled={submitting}
          ></textarea>
        </label>
      </div>

      <footer>
        <button type="button" class="btn btn-ghost" onclick={onCancel} disabled={submitting}>
          Cancel
        </button>
        <button
          type="button"
          class="btn btn-warning"
          data-testid="deactivation-confirm"
          onclick={confirm}
          disabled={submitting || reason.trim().length === 0}
        >
          {submitting ? 'Deactivating…' : `Deactivate ${target}`}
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
    margin-bottom: 0.75rem;
  }
  header h3 { margin: 0; color: #1a365d; font-size: 1.05rem; }
  .modal-close {
    background: none; border: none; font-size: 1.5rem;
    cursor: pointer; color: #6b7280; line-height: 1;
  }
  .modal-close:disabled { opacity: 0.4; cursor: not-allowed; }
  .form-grid { display: flex; flex-direction: column; gap: 0.75rem; }
  .form-grid label {
    display: flex; flex-direction: column; gap: 0.25rem;
    font-size: 0.85rem; color: #374151; font-weight: 500;
  }
  .form-grid select, .form-grid textarea {
    padding: 0.5rem 0.6rem; border: 1px solid #e2e8f0; border-radius: 4px;
    font-family: inherit; font-size: 0.85rem;
  }
  .form-grid textarea { font-family: inherit; resize: vertical; }
  .required { color: #b91c1c; font-weight: 700; }
  footer { display: flex; justify-content: flex-end; gap: 0.5rem; margin-top: 1.25rem; }
  .btn { padding: 0.5rem 1rem; border-radius: 6px; border: none; cursor: pointer; font-size: 0.9rem; }
  .btn:disabled { opacity: 0.5; cursor: not-allowed; }
  .btn-warning { background: #f59e0b; color: white; }
  .btn-warning:hover:not(:disabled) { background: #d97706; }
  .btn-ghost { background: transparent; color: #6b7280; border: 1px solid #e5e7eb; }
  .btn-ghost:hover:not(:disabled) { background: #f3f4f6; }
</style>
