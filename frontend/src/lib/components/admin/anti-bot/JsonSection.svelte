<script lang="ts">
	interface Props {
		title: string;
		data: unknown;
	}

	let { title, data }: Props = $props();

	function formatJson(obj: unknown): string {
		if (typeof obj === 'string') return obj;
		if (typeof obj === 'number') return obj.toString();
		if (typeof obj === 'boolean') return obj ? 'true' : 'false';
		try {
			return JSON.stringify(obj, null, 2);
		} catch {
			return String(obj);
		}
	}
</script>

<div class="section">
	<h2 class="section-title">{title}</h2>
	<div class="json-display">
		<pre>{formatJson(data)}</pre>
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

	.json-display {
		background: #f5f5f5;
		border: 1px solid #ddd;
		border-radius: 8px;
		padding: 1rem;
		overflow-x: auto;
		font-family: 'Monaco', 'Courier New', monospace;
		font-size: 0.85rem;
		color: #333;
	}

	.json-display pre {
		margin: 0;
		white-space: pre-wrap;
		word-wrap: break-word;
	}
</style>
