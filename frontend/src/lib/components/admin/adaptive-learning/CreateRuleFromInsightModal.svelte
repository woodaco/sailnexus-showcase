<script lang="ts">
  import { apiService } from '$lib/services/apiService';
  import { notifications } from '$lib/stores/toastStore.svelte';

  interface InsightSnapshot {
    id: string;
    title: string;
    description: string;
    category: string;
    type: string;
    confidence: number;
  }

  interface Props {
    insight: InsightSnapshot;
    onClose: () => void;
    onCreated?: () => void;
  }

  const { insight, onClose, onCreated }: Props = $props();

  // Initialize from prop once via $effect rather than referencing the
  // prop inline in $state initializers — keeps Svelte's
  // state_referenced_locally lint happy and means a re-opened modal
  // with a different insight resets fields cleanly.
  let ruleName = $state('');
  let ruleDescription = $state('');
  let ruleType = $state('');
  let ruleCategory = $state('');
  $effect(() => {
    ruleName = `from_insight::${insight.id}`;
    ruleDescription = insight.description;
    ruleType = insight.category || 'extraction';
    ruleCategory = insight.type || 'extraction';
  });
  let scraperId = $state<string>('');
  let domain = $state('');
  let fieldName = $state('');
  let priority = $state(50);
  let conditionsJson = $state('[]');
  let actionsJson = $state('[]');
  let saving = $state(false);
  let validationError = $state<string | null>(null);

  async function save() {
    validationError = null;

    let conditions: unknown;
    let actions: unknown;
    try {
      conditions = conditionsJson.trim() ? JSON.parse(conditionsJson) : [];
    } catch {
      validationError = 'Conditions JSON is not valid.';
      return;
    }
    try {
      actions = actionsJson.trim() ? JSON.parse(actionsJson) : [];
    } catch {
      validationError = 'Actions JSON is not valid.';
      return;
    }

    try {
      saving = true;
      const res = await apiService.post(
        `/api/SemanticIntelligence/learning/insights/${encodeURIComponent(insight.id)}/create-rule`,
        {
          insightId: insight.id,
          ruleName,
          ruleDescription,
          ruleType,
          ruleCategory,
          scraperId: scraperId === '' ? null : Number(scraperId),
          domain: domain || null,
          fieldName: fieldName || null,
          priority,
          confidenceScore: insight.confidence,
          impactScore: 0.5,
          conditions,
          actions,
        }
      );
      if (!res.success) throw new Error(res.error || 'Create rule failed');
      notifications.add({
        type: 'success',
        title: 'Rule proposed',
        message: 'A rule_proposed envelope was published; the Rules tab will reflect it momentarily.',
        duration: 4000,
      });
      onCreated?.();
      onClose();
    } catch (err) {
      validationError = err instanceof Error ? err.message : String(err);
    } finally {
      saving = false;
    }
  }
</script>

<div
  class="modal-backdrop"
  role="presentation"
  onclick={(e) => { if (e.target === e.currentTarget) onClose(); }}
>
  <div class="modal" role="dialog" aria-modal="true" aria-labelledby="modal-title" data-testid="create-rule-modal">
    <header>
      <h3 id="modal-title">Create rule from insight</h3>
      <button type="button" class="modal-close" onclick={onClose} aria-label="Close">×</button>
    </header>
    <p class="modal-context">
      <strong>{insight.title}</strong> — {insight.category} · confidence {(insight.confidence * 100).toFixed(0)}%
    </p>

    <div class="form-grid">
      <label>
        Rule name
        <input type="text" bind:value={ruleName} data-testid="create-rule-name" />
      </label>
      <label>
        Rule type
        <input type="text" bind:value={ruleType} placeholder="e.g. extraction, validation" />
      </label>
      <label>
        Category
        <input type="text" bind:value={ruleCategory} placeholder="e.g. extraction, recommendation" />
      </label>
      <label>
        Scraper ID <span class="hint">(optional)</span>
        <input type="number" min="0" bind:value={scraperId} placeholder="leave blank for global" />
      </label>
      <label>
        Domain <span class="hint">(optional)</span>
        <input type="text" bind:value={domain} placeholder="e.g. yachtworld.com" />
      </label>
      <label>
        Field name <span class="hint">(optional)</span>
        <input type="text" bind:value={fieldName} placeholder="e.g. price" />
      </label>
      <label>
        Priority
        <input type="number" min="0" max="100" bind:value={priority} />
      </label>
      <label class="span-2">
        Description
        <textarea rows="2" bind:value={ruleDescription}></textarea>
      </label>
      <label class="span-2">
        Conditions JSON
        <textarea rows="4" bind:value={conditionsJson} spellcheck="false"></textarea>
      </label>
      <label class="span-2">
        Actions JSON
        <textarea rows="4" bind:value={actionsJson} spellcheck="false"></textarea>
      </label>
    </div>

    {#if validationError}
      <p class="error">{validationError}</p>
    {/if}

    <footer>
      <button type="button" class="btn btn-ghost" onclick={onClose} disabled={saving}>Cancel</button>
      <button type="button" class="btn btn-primary" data-testid="create-rule-submit" onclick={save} disabled={saving}>
        {saving ? '⏳ Publishing…' : '🚀 Publish rule_proposed'}
      </button>
    </footer>
  </div>
</div>

<style>
  .modal-backdrop {
    position: fixed; inset: 0; background: rgba(15, 23, 42, 0.6);
    display: flex; align-items: center; justify-content: center; z-index: 1000;
    padding: 1rem;
  }
  .modal {
    background: white; border-radius: 12px; padding: 1.25rem 1.5rem;
    width: 100%; max-width: 720px; max-height: 92vh; overflow-y: auto;
    box-shadow: 0 12px 30px rgba(15, 23, 42, 0.2);
  }
  header {
    display: flex; justify-content: space-between; align-items: center;
    margin-bottom: 0.25rem;
  }
  header h3 { margin: 0; color: #1a365d; }
  .modal-close {
    background: none; border: none; font-size: 1.5rem;
    cursor: pointer; color: #6b7280; line-height: 1;
  }
  .modal-context { margin: 0 0 1rem 0; color: #4b5563; font-size: 0.9rem; }
  .form-grid {
    display: grid; grid-template-columns: repeat(2, 1fr); gap: 0.75rem;
  }
  .form-grid label { display: flex; flex-direction: column; gap: 0.25rem; font-size: 0.85rem; color: #374151; }
  .form-grid label.span-2 { grid-column: 1 / -1; }
  .form-grid input, .form-grid textarea {
    padding: 0.45rem 0.6rem; border: 1px solid #e2e8f0; border-radius: 4px;
    font-family: inherit; font-size: 0.85rem;
  }
  .form-grid textarea { font-family: monospace; }
  .hint { color: #9ca3af; font-weight: normal; }
  .error { color: #b91c1c; margin: 0.75rem 0 0 0; font-size: 0.85rem; }
  footer { display: flex; justify-content: flex-end; gap: 0.5rem; margin-top: 1rem; }
  .btn { padding: 0.5rem 1rem; border-radius: 6px; border: none; cursor: pointer; font-size: 0.9rem; }
  .btn:disabled { opacity: 0.5; cursor: not-allowed; }
  .btn-primary { background: #4338ca; color: white; }
  .btn-primary:hover:not(:disabled) { background: #3730a3; }
  .btn-ghost { background: transparent; color: #6b7280; border: 1px solid #e5e7eb; }
  .btn-ghost:hover:not(:disabled) { background: #f3f4f6; }
</style>
