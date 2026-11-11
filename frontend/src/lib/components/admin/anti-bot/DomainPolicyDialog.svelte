<script lang="ts">
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import * as Dialog from '$lib/components/ui/dialog';

	type FetchStrategy = 'auto' | 'playwright' | 'flaresolverr' | 'direct';

	interface ProxyProvider {
		id: number;
		name: string;
		providerType: string;
		isEnabled: boolean;
	}

	interface Props {
		open: boolean;
		domain: string;
		onClose: () => void;
		onSaved: () => void | Promise<void>;
	}

	let { open = $bindable(), domain, onClose, onSaved }: Props = $props();

	let strategy = $state<FetchStrategy>('auto');
	let proxyPoolId = $state<number | null>(null);
	let providers = $state<ProxyProvider[]>([]);
	let loadingProviders = $state(false);
	let saving = $state(false);
	let providerLoadError = $state<string | null>(null);

	// Reset form + load providers whenever the dialog (re)opens with a new domain.
	$effect(() => {
		if (open && domain) {
			strategy = 'auto';
			proxyPoolId = null;
			void loadProviders();
		}
	});

	async function loadProviders() {
		loadingProviders = true;
		providerLoadError = null;
		try {
			const response = await apiService.getProxyProviders<ProxyProvider>();
			if (!response.success || !response.data) {
				throw new Error(response.error ?? `HTTP ${response.statusCode ?? 'error'}`);
			}
			providers = response.data;
		} catch (err) {
			providerLoadError = err instanceof Error ? err.message : 'Failed to load proxy providers';
			providers = [];
		} finally {
			loadingProviders = false;
		}
	}

	async function save() {
		if (saving) return;
		saving = true;
		try {
			const response = await apiService.setAntiBotDomainConfig(domain, {
				fetchStrategy: strategy,
				proxyPoolId: proxyPoolId,
			});
			if (!response.success) {
				throw new Error(response.error ?? `HTTP ${response.statusCode ?? 'error'}`);
			}

			notifications.add({
				type: 'success',
				title: 'Domain Policy Saved',
				message: `Override applied for ${domain}`,
				duration: 3000,
			});

			open = false;
			await onSaved();
		} catch (err) {
			notifications.add({
				type: 'error',
				title: 'Save Failed',
				message: err instanceof Error ? err.message : 'Failed to save domain policy',
				duration: 5000,
			});
		} finally {
			saving = false;
		}
	}

	function handleCancel() {
		if (saving) return;
		open = false;
		onClose();
	}

	function onProxyChange(e: Event) {
		const value = (e.currentTarget as HTMLSelectElement).value;
		proxyPoolId = value === '' ? null : Number(value);
	}

	function onStrategyChange(e: Event) {
		strategy = (e.currentTarget as HTMLSelectElement).value as FetchStrategy;
	}
</script>

<Dialog.Root bind:open>
	<Dialog.Content class="sm:max-w-md">
		<Dialog.Header>
			<Dialog.Title>Edit Domain Policy</Dialog.Title>
			<Dialog.Description>
				Override the auto-learned fetch strategy and pin a proxy pool for
				<strong>{domain}</strong>.
			</Dialog.Description>
		</Dialog.Header>

		<div class="policy-form">
			<div class="form-row">
				<label class="form-label" for="dp-strategy">Fetch Strategy</label>
				<select
					id="dp-strategy"
					class="form-input"
					value={strategy}
					onchange={onStrategyChange}
					disabled={saving}
				>
					<option value="auto">Auto (let learner decide)</option>
					<option value="playwright">Playwright (headed browser)</option>
					<option value="flaresolverr">FlareSolverr (Cloudflare bypass)</option>
					<option value="direct">Direct HTTP only</option>
				</select>
				<p class="form-hint">
					"Auto" clears the override and re-enables the strategy learner for this domain.
				</p>
			</div>

			<div class="form-row">
				<label class="form-label" for="dp-proxy">Proxy Pool</label>
				{#if loadingProviders}
					<p class="form-hint">Loading proxy pools…</p>
				{:else if providerLoadError}
					<p class="form-error" role="alert">{providerLoadError}</p>
				{:else}
					<select
						id="dp-proxy"
						class="form-input"
						value={proxyPoolId === null ? '' : String(proxyPoolId)}
						onchange={onProxyChange}
						disabled={saving}
					>
						<option value="">No pin (system default)</option>
						{#each providers as provider (provider.id)}
							<option value={String(provider.id)}>
								{provider.name} ({provider.providerType}){provider.isEnabled ? '' : ' — disabled'}
							</option>
						{/each}
					</select>
					<p class="form-hint">Pin a proxy provider for this domain, or leave unset.</p>
				{/if}
			</div>
		</div>

		<Dialog.Footer>
			<button
				type="button"
				class="btn btn-secondary"
				onclick={handleCancel}
				disabled={saving}
			>
				Cancel
			</button>
			<button
				type="button"
				class="btn btn-primary"
				onclick={save}
				disabled={saving || loadingProviders}
			>
				{saving ? 'Saving…' : 'Save Policy'}
			</button>
		</Dialog.Footer>
	</Dialog.Content>
</Dialog.Root>

<style>
	.policy-form {
		display: flex;
		flex-direction: column;
		gap: 1.25rem;
		padding: 0.5rem 0;
	}

	.form-row {
		display: flex;
		flex-direction: column;
		gap: 0.4rem;
	}

	.form-label {
		font-weight: 600;
		color: #1a365d;
		font-size: 0.9rem;
	}

	.form-input {
		width: 100%;
		padding: 0.55rem 0.75rem;
		border: 1px solid #cbd5e0;
		border-radius: 6px;
		background: white;
		color: #1a365d;
		font-size: 0.9rem;
	}

	.form-input:disabled {
		opacity: 0.6;
		cursor: not-allowed;
	}

	.form-hint {
		color: #666;
		font-size: 0.8rem;
		margin: 0;
	}

	.form-error {
		color: #dc3545;
		font-size: 0.85rem;
		margin: 0;
	}

	.btn {
		padding: 0.55rem 1rem;
		border: none;
		border-radius: 6px;
		font-size: 0.9rem;
		cursor: pointer;
		transition: all 0.2s;
	}

	.btn:disabled {
		opacity: 0.6;
		cursor: not-allowed;
	}

	.btn-primary {
		background: #007bff;
		color: white;
	}

	.btn-primary:hover:not(:disabled) {
		background: #0056b3;
	}

	.btn-secondary {
		background: #6c757d;
		color: white;
	}

	.btn-secondary:hover:not(:disabled) {
		background: #545b62;
	}
</style>
