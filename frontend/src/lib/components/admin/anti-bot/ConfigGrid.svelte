<script lang="ts">
	interface Config {
		defaultFetchStrategy: string;
		enableSessionWarmup: boolean;
		sessionTtlSeconds: number;
		rateLimitMinDelayMs: number;
		rateLimitMaxDelayMs: number;
		rateLimitMaxConcurrentPerDomain: number;
		protectedDomains: string[];
	}

	interface Props {
		config: Config;
	}

	let { config }: Props = $props();
</script>

<div class="section">
	<h2 class="section-title">Configuration</h2>
	<div class="config-grid">
		<div class="config-item">
			<span class="config-label">Default Strategy</span>
			<span class="config-value">{config.defaultFetchStrategy}</span>
		</div>
		<div class="config-item">
			<span class="config-label">Session TTL</span>
			<span class="config-value">{config.sessionTtlSeconds}s</span>
		</div>
		<div class="config-item">
			<span class="config-label">Rate Limit Delay</span>
			<span class="config-value"
				>{config.rateLimitMinDelayMs}-{config.rateLimitMaxDelayMs}ms</span
			>
		</div>
		<div class="config-item">
			<span class="config-label">Max Concurrent</span>
			<span class="config-value">{config.rateLimitMaxConcurrentPerDomain}</span>
		</div>
		<div class="config-item">
			<span class="config-label">Session Warmup</span>
			<span class="config-value">{config.enableSessionWarmup ? 'Enabled' : 'Disabled'}</span>
		</div>
		<div class="config-item">
			<span class="config-label">Protected Domains</span>
			<span class="config-value">{config.protectedDomains.length} domains</span>
		</div>
	</div>
</div>

<style>
	.section {
		margin-bottom: 2rem;
	}

	.section-title {
		font-size: 1.25rem;
		font-weight: 600;
		margin-bottom: 1rem;
		color: #1a365d;
		display: flex;
		align-items: center;
		gap: 0.5rem;
	}

	.config-grid {
		display: grid;
		grid-template-columns: repeat(auto-fit, minmax(250px, 1fr));
		gap: 1rem;
		margin-bottom: 1.5rem;
	}

	.config-item {
		background: #f8f9fa;
		padding: 1rem;
		border-radius: 8px;
		border-left: 4px solid #007bff;
		display: flex;
		flex-direction: column;
		gap: 0.5rem;
	}

	.config-label {
		color: #666;
		font-size: 0.9rem;
		font-weight: 500;
	}

	.config-value {
		color: #1a365d;
		font-size: 1.1rem;
		font-weight: 600;
		font-family: monospace;
	}
</style>
