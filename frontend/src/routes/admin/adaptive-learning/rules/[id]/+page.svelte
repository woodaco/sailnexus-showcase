<script lang="ts">
  import { onMount } from 'svelte';
  import { page } from '$app/stores';
  import { goto } from '$app/navigation';
  import { apiService } from '$lib/services/apiService';
  import { notifications } from '$lib/stores/toastStore.svelte';
  import DeactivationReasonModal from '$lib/components/admin/adaptive-learning/DeactivationReasonModal.svelte';

  let deactivateModalOpen = $state(false);

  interface ApplicationRow {
    id: number;
    appliedAt: string;
    outcome: 'Succeeded' | 'Failed' | 'Skipped';
    domain: string | null;
    extractedFieldName: string | null;
    beforeValue: string | null;
    afterValue: string | null;
    failureReason: string | null;
    durationMs: number;
    scraperRunId: number | null;
    boatListingId: number | null;
  }

  interface DomainBreakdownRow {
    domain: string;
    total: number;
    succeeded: number;
    failed: number;
    skipped: number;
  }

  interface RuleDetail {
    id: number;
    ruleId: string;
    ruleName: string;
    ruleDescription: string | null;
    ruleType: string;
    ruleCategory: string | null;
    scraperId: number;
    scraperName: string | null;
    domain: string | null;
    fieldName: string | null;
    priority: number;
    confidenceScore: number;
    impactScore: number;
    performanceScore: number;
    applicationCount: number;
    successCount: number;
    isActive: boolean;
    ruleVersion: number;
    deactivatedAt: string | null;
    deactivationReason: string | null;
    deactivationCategory: string | null;
    lastAppliedAt: string | null;
    createdAt: string;
    updatedAt: string;
    conditionsJson: string | null;
    actionsJson: string | null;
    metadataJson: string | null;
    applications: ApplicationRow[];
    domainBreakdown: DomainBreakdownRow[];
  }

  let detail = $state<RuleDetail | null>(null);
  let loading = $state(false);
  let error = $state<string | null>(null);
  let confirmingDelete = $state(false);

  const ruleId = $derived(Number($page.params.id));

  // Paginate applications client-side (max 200 are returned by the API).
  let appsPage = $state(1);
  const APPS_PAGE_SIZE = 25;
  const pagedApps = $derived.by(() => {
    if (!detail?.applications) return [] as ApplicationRow[];
    const start = (appsPage - 1) * APPS_PAGE_SIZE;
    return detail.applications.slice(start, start + APPS_PAGE_SIZE);
  });
  const totalAppPages = $derived(detail ? Math.max(1, Math.ceil(detail.applications.length / APPS_PAGE_SIZE)) : 1);

  async function load() {
    if (Number.isNaN(ruleId)) return;
    try {
      loading = true;
      error = null;
      const res = await apiService.get<RuleDetail>(`/api/SemanticIntelligence/learning/rules/${ruleId}`);
      if (!res.success || !res.data) throw new Error(res.error || 'Failed to load rule detail');
      detail = res.data;
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load rule detail';
    } finally {
      loading = false;
    }
  }

  function openDeactivateModal() {
    if (!detail) return;
    deactivateModalOpen = true;
  }

  async function confirmDeactivate(reason: string, category: string) {
    try {
      const res = await apiService.post(
        `/api/SemanticIntelligence/learning/rules/${ruleId}/deactivate`,
        { reason, category }
      );
      if (!res.success) throw new Error(res.error || 'Failed to deactivate');
      notifications.add({
        type: 'success',
        title: 'Rule deactivated',
        message: `${category}: ${reason}`,
        duration: 3000,
      });
      deactivateModalOpen = false;
      await load();
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Deactivation failed',
        message: err instanceof Error ? err.message : String(err),
        duration: 5000,
      });
    }
  }

  async function activate() {
    try {
      const res = await apiService.post(`/api/SemanticIntelligence/learning/rules/${ruleId}/activate`);
      if (!res.success) throw new Error(res.error || 'Failed to activate');
      notifications.add({ type: 'success', title: 'Rule activated', message: '', duration: 3000 });
      await load();
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Activation failed',
        message: err instanceof Error ? err.message : String(err),
        duration: 5000,
      });
    }
  }

  async function deleteRule() {
    if (!confirmingDelete) {
      confirmingDelete = true;
      setTimeout(() => (confirmingDelete = false), 5000);
      return;
    }
    try {
      const res = await apiService.delete(`/api/SemanticIntelligence/learning/rules/${ruleId}`);
      if (!res.success) throw new Error(res.error || 'Failed to delete');
      notifications.add({ type: 'success', title: 'Rule deleted', message: '', duration: 3000 });
      await goto('/admin/adaptive-learning/rules');
    } catch (err) {
      notifications.add({
        type: 'error',
        title: 'Delete failed',
        message: err instanceof Error ? err.message : String(err),
        duration: 5000,
      });
    }
  }

  function prettyJson(raw: string | null | undefined): string {
    if (!raw) return '—';
    try {
      return JSON.stringify(JSON.parse(raw), null, 2);
    } catch {
      return raw;
    }
  }

  onMount(load);
</script>

<div class="rule-detail">
  <a class="back-link" href="/admin/adaptive-learning/rules">← Back to rules</a>

  {#if loading}
    <p class="state">Loading rule…</p>
  {:else if error}
    <p class="state error">{error}</p>
  {:else if detail}
    <header class="rule-header">
      <div>
        <h2>{detail.ruleName}</h2>
        <p class="rule-subtitle">
          <span class="badge type">{detail.ruleType}</span>
          {#if detail.ruleCategory}<span class="badge cat">{detail.ruleCategory}</span>{/if}
          <span class="badge version">v{detail.ruleVersion}</span>
          {#if detail.isActive}
            <span class="badge active">active</span>
          {:else}
            <span class="badge inactive">inactive</span>
          {/if}
        </p>
        {#if detail.ruleDescription}
          <p class="rule-description">{detail.ruleDescription}</p>
        {/if}
      </div>
      <div class="rule-actions">
        {#if detail.isActive}
          <button type="button" class="btn btn-secondary" data-testid="rule-deactivate" onclick={openDeactivateModal}>⏸ Deactivate</button>
        {:else}
          <button type="button" class="btn btn-primary" onclick={activate}>▶ Activate</button>
        {/if}
        <button
          type="button"
          class="btn btn-danger"
          onclick={deleteRule}
        >
          {confirmingDelete ? '⚠ Click again to delete' : '🗑 Delete'}
        </button>
      </div>
    </header>

    <section class="card-grid">
      <div class="card">
        <h4>Scraper</h4>
        <p>{detail.scraperName ?? `#${detail.scraperId}`}</p>
      </div>
      <div class="card">
        <h4>Domain / Field</h4>
        <p>{detail.domain ?? '*'} / {detail.fieldName ?? '*'}</p>
      </div>
      <div class="card">
        <h4>Performance</h4>
        <p>{(detail.performanceScore * 100).toFixed(1)}%</p>
      </div>
      <div class="card">
        <h4>Confidence</h4>
        <p>{(detail.confidenceScore * 100).toFixed(1)}%</p>
      </div>
      <div class="card">
        <h4>Impact</h4>
        <p>{(detail.impactScore * 100).toFixed(1)}%</p>
      </div>
      <div class="card">
        <h4>Priority</h4>
        <p>{detail.priority}</p>
      </div>
      <div class="card">
        <h4>Applications</h4>
        <p>{detail.applicationCount} ({detail.successCount} succeeded)</p>
      </div>
      <div class="card">
        <h4>Last Applied</h4>
        <p>{detail.lastAppliedAt ? new Date(detail.lastAppliedAt).toLocaleString() : '—'}</p>
      </div>
    </section>

    {#if !detail.isActive && detail.deactivationReason}
      <div class="deactivation-banner" data-testid="rule-deactivated-banner">
        <strong>Deactivated</strong>
        {#if detail.deactivationCategory}
          <span class="category-chip" data-testid="rule-deactivation-category">{detail.deactivationCategory}</span>
        {/if}
        {detail.deactivatedAt ? `at ${new Date(detail.deactivatedAt).toLocaleString()}` : ''}:
        {detail.deactivationReason}
      </div>
    {/if}

    <section class="json-grid">
      <div class="json-card">
        <h4>Conditions</h4>
        <pre>{prettyJson(detail.conditionsJson)}</pre>
      </div>
      <div class="json-card">
        <h4>Actions</h4>
        <pre>{prettyJson(detail.actionsJson)}</pre>
      </div>
      {#if detail.metadataJson}
        <div class="json-card">
          <h4>Metadata</h4>
          <pre>{prettyJson(detail.metadataJson)}</pre>
        </div>
      {/if}
    </section>

    {#if detail.domainBreakdown.length > 0}
      <section class="domain-section">
        <h3>Per-domain breakdown</h3>
        <table>
          <thead>
            <tr>
              <th>Domain</th>
              <th class="num">Total</th>
              <th class="num">Succeeded</th>
              <th class="num">Failed</th>
              <th class="num">Skipped</th>
              <th class="num">Success rate</th>
            </tr>
          </thead>
          <tbody>
            {#each detail.domainBreakdown as row (row.domain)}
              <tr>
                <td>{row.domain}</td>
                <td class="num">{row.total}</td>
                <td class="num">{row.succeeded}</td>
                <td class="num">{row.failed}</td>
                <td class="num">{row.skipped}</td>
                <td class="num">{((row.succeeded / Math.max(1, row.total)) * 100).toFixed(1)}%</td>
              </tr>
            {/each}
          </tbody>
        </table>
      </section>
    {/if}

    <section class="applications-section">
      <div class="apps-header">
        <h3>Application history ({detail.applications.length} most recent)</h3>
        <div class="pager">
          <button type="button" class="btn btn-mini" disabled={appsPage === 1} onclick={() => (appsPage = Math.max(1, appsPage - 1))}>‹</button>
          <span>{appsPage} / {totalAppPages}</span>
          <button type="button" class="btn btn-mini" disabled={appsPage >= totalAppPages} onclick={() => (appsPage = Math.min(totalAppPages, appsPage + 1))}>›</button>
        </div>
      </div>

      {#if detail.applications.length === 0}
        <p class="state">No applications recorded for this rule yet.</p>
      {:else}
        <table>
          <thead>
            <tr>
              <th>Applied at</th>
              <th>Outcome</th>
              <th>Domain</th>
              <th>Field</th>
              <th>Before → After</th>
              <th>Reason</th>
              <th class="num">Duration</th>
            </tr>
          </thead>
          <tbody>
            {#each pagedApps as app (app.id)}
              <tr>
                <td>{new Date(app.appliedAt).toLocaleString()}</td>
                <td>
                  <span class="badge outcome-{app.outcome.toLowerCase()}">{app.outcome}</span>
                </td>
                <td>{app.domain ?? '—'}</td>
                <td>{app.extractedFieldName ?? '—'}</td>
                <td class="diff">
                  {#if app.beforeValue || app.afterValue}
                    <span class="before">{app.beforeValue ?? '—'}</span>
                    →
                    <span class="after">{app.afterValue ?? '—'}</span>
                  {:else}
                    —
                  {/if}
                </td>
                <td>{app.failureReason ?? '—'}</td>
                <td class="num">{app.durationMs} ms</td>
              </tr>
            {/each}
          </tbody>
        </table>
      {/if}
    </section>
  {/if}
</div>

<DeactivationReasonModal
  open={deactivateModalOpen}
  target={`rule "${detail?.ruleName ?? ''}"`}
  onConfirm={confirmDeactivate}
  onCancel={() => { deactivateModalOpen = false; }}
/>

<style>
  .rule-detail { padding: 2rem; max-width: 1400px; margin: 0 auto; }
  .back-link { color: #4338ca; text-decoration: none; font-size: 0.9rem; }
  .back-link:hover { text-decoration: underline; }
  .rule-header {
    display: flex; justify-content: space-between; align-items: flex-start;
    gap: 1rem; margin: 1rem 0 1.5rem 0;
  }
  .rule-header h2 { margin: 0 0 0.5rem 0; color: #1a365d; }
  .rule-subtitle { display: flex; gap: 0.5rem; margin: 0 0 0.5rem 0; align-items: center; flex-wrap: wrap; }
  .rule-description { color: #444; margin: 0.5rem 0 0 0; }
  .rule-actions { display: flex; gap: 0.5rem; flex-shrink: 0; }
  .badge {
    padding: 0.2rem 0.6rem; border-radius: 999px;
    font-size: 0.75rem; font-weight: 600; text-transform: uppercase;
  }
  .badge.type, .badge.cat, .badge.version { background: #e0f2fe; color: #0369a1; }
  .badge.active { background: #ecfccb; color: #4d7c0f; }
  .badge.inactive { background: #fde2e2; color: #b91c1c; }
  .badge.outcome-succeeded { background: #ecfccb; color: #4d7c0f; }
  .badge.outcome-failed { background: #fde2e2; color: #b91c1c; }
  .badge.outcome-skipped { background: #f3f4f6; color: #4b5563; }
  .card-grid {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
    gap: 0.75rem;
    margin-bottom: 1.5rem;
  }
  .card {
    background: white; border: 1px solid #e2e8f0; border-radius: 8px; padding: 0.75rem 1rem;
  }
  .card h4 { margin: 0 0 0.25rem 0; font-size: 0.75rem; color: #888; text-transform: uppercase; letter-spacing: 0.05em; }
  .card p { margin: 0; color: #1a365d; font-weight: 600; }
  .deactivation-banner {
    background: #fef3c7; border-left: 4px solid #d97706; padding: 0.75rem 1rem;
    border-radius: 4px; margin-bottom: 1.5rem; color: #92400e;
  }
  .category-chip {
    display: inline-block; background: #d97706; color: white; padding: 0.1rem 0.5rem;
    border-radius: 999px; font-size: 0.7rem; font-weight: 600; margin: 0 0.4rem;
    text-transform: uppercase; letter-spacing: 0.04em;
  }
  .json-grid {
    display: grid; grid-template-columns: repeat(auto-fit, minmax(360px, 1fr));
    gap: 1rem; margin-bottom: 1.5rem;
  }
  .json-card {
    background: #f8fafc; border: 1px solid #e2e8f0; border-radius: 8px; padding: 1rem;
  }
  .json-card h4 { margin: 0 0 0.5rem 0; color: #1a365d; font-size: 0.95rem; }
  .json-card pre {
    margin: 0; padding: 0.5rem; background: #1a202c; color: #e2e8f0;
    border-radius: 4px; overflow-x: auto; font-size: 0.8rem;
    max-height: 240px;
  }
  .domain-section, .applications-section { margin-bottom: 1.5rem; }
  .apps-header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.5rem; }
  .pager { display: flex; gap: 0.5rem; align-items: center; font-size: 0.9rem; color: #4b5563; }
  table { width: 100%; border-collapse: collapse; background: white; border-radius: 8px; overflow: hidden; }
  thead { background: #f8fafc; }
  th { text-align: left; padding: 0.5rem 0.75rem; font-size: 0.8rem; color: #4b5563; }
  td { padding: 0.5rem 0.75rem; font-size: 0.85rem; border-top: 1px solid #f3f4f6; }
  .num { text-align: right; font-variant-numeric: tabular-nums; }
  .diff .before { color: #b91c1c; font-family: monospace; }
  .diff .after { color: #15803d; font-family: monospace; }
  .state { color: #6b7280; padding: 1rem 0; }
  .state.error { color: #b91c1c; }
  .btn { padding: 0.5rem 1rem; border: none; border-radius: 6px; cursor: pointer; font-size: 0.85rem; }
  .btn:disabled { opacity: 0.5; cursor: not-allowed; }
  .btn-primary { background: #4338ca; color: white; }
  .btn-secondary { background: #6b7280; color: white; }
  .btn-danger { background: #dc2626; color: white; }
  .btn-mini { padding: 0.25rem 0.5rem; font-size: 0.85rem; background: #e5e7eb; color: #374151; }
</style>
