<script lang="ts">
	interface Breaker {
		status: string;
		failureCount: number;
		lastFailure?: string;
	}

	interface Props {
		domain: string;
		breaker: Breaker;
		isResetting: boolean;
		onReset: (domain: string) => void;
		onEdit: (domain: string) => void;
	}

	let { domain, breaker, isResetting, onReset, onEdit }: Props = $props();

	function getCircuitBreakerColor(status: string): string {
		switch (status?.toLowerCase()) {
			case 'closed':
				return '#10b981';
			case 'open':
				return '#ef4444';
			case 'half-open':
				return '#f59e0b';
			default:
				return '#6b7280';
		}
	}

	const color = $derived(getCircuitBreakerColor(breaker.status));
</script>

<div class="breaker-card">
	<div class="breaker-header">
		<div class="breaker-domain">{domain}</div>
		<div
			class="breaker-status"
			style="background-color: {color}40; color: {color}; border: 1px solid {color}"
		>
			{breaker.status}
		</div>
	</div>
	<div class="breaker-details">
		<div class="detail-row">
			<span class="detail-label">Failures</span>
			<span class="detail-value">{breaker.failureCount}</span>
		</div>
		{#if breaker.lastFailure}
			<div class="detail-row">
				<span class="detail-label">Last Failure</span>
				<span class="detail-value text-xs">{new Date(breaker.lastFailure).toLocaleString()}</span>
			</div>
		{/if}
	</div>
	<div class="breaker-actions">
		<button
			type="button"
			class="btn btn-sm btn-primary"
			onclick={() => onEdit(domain)}
			disabled={isResetting}
			title="Override fetch strategy / proxy pool for this domain"
		>
			Edit
		</button>
		<button
			type="button"
			class="btn btn-sm btn-secondary"
			onclick={() => onReset(domain)}
			disabled={isResetting}
			title="Reset circuit breaker for this domain"
		>
			{isResetting ? 'Resetting...' : 'Reset'}
		</button>
	</div>
</div>

<style>
	.breaker-card {
		background: white;
		border: 1px solid #e2e8f0;
		border-radius: 8px;
		padding: 1.5rem;
		display: flex;
		flex-direction: column;
		gap: 1rem;
		box-shadow: 0 1px 3px rgba(0, 0, 0, 0.1);
	}

	.breaker-header {
		display: flex;
		justify-content: space-between;
		align-items: flex-start;
		gap: 1rem;
	}

	.breaker-domain {
		font-weight: 600;
		color: #1a365d;
		font-family: monospace;
		word-break: break-all;
		flex: 1;
	}

	.breaker-status {
		padding: 0.35rem 0.75rem;
		border-radius: 4px;
		font-size: 0.8rem;
		font-weight: 600;
		text-transform: uppercase;
		white-space: nowrap;
	}

	.breaker-details {
		background: #f8f9fa;
		padding: 0.75rem;
		border-radius: 6px;
	}

	.detail-row {
		display: flex;
		justify-content: space-between;
		font-size: 0.9rem;
		margin-bottom: 0.5rem;
	}

	.detail-row:last-child {
		margin-bottom: 0;
	}

	.detail-label {
		color: #666;
		font-weight: 500;
	}

	.detail-value {
		color: #1a365d;
		font-family: monospace;
	}

	.detail-value.text-xs {
		font-size: 0.75rem;
	}

	.btn {
		padding: 0.6rem 1rem;
		border: none;
		border-radius: 6px;
		font-size: 0.9rem;
		cursor: pointer;
		transition: all 0.2s;
		display: inline-flex;
		align-items: center;
		gap: 0.5rem;
		white-space: nowrap;
	}

	.btn:disabled {
		opacity: 0.6;
		cursor: not-allowed;
	}

	.btn-secondary {
		background: #6c757d;
		color: white;
	}

	.btn-secondary:hover:not(:disabled) {
		background: #545b62;
	}

	.btn-primary {
		background: #007bff;
		color: white;
	}

	.btn-primary:hover:not(:disabled) {
		background: #0056b3;
	}

	.btn-sm {
		padding: 0.4rem 0.75rem;
		font-size: 0.85rem;
	}

	.breaker-actions {
		display: flex;
		gap: 0.5rem;
		flex-wrap: wrap;
	}
</style>
