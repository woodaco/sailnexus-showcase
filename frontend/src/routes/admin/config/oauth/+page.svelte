<script lang="ts">
	import { onMount } from 'svelte';
	import { AdminPage } from '$lib/components/admin/shell';
	import { apiService } from '$lib/services/apiService';
	import { toastStore } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';
	import { KeyRound, Loader2, Save, Shield, CheckCircle2, XCircle } from '@lucide/svelte';

	type OAuthConfigDto = {
		googleEnabled: boolean;
		googleClientId: string | null;
		googleSecretConfigured: boolean;
		appleEnabled: boolean;
		appleClientId: string | null;
		appleTeamId: string | null;
		appleKeyId: string | null;
		applePrivateKeyConfigured: boolean;
		callbackBaseUrl: string;
		frontendCallbackPath: string;
		updatedAt: string | null;
	};

	let loading = $state(true);
	let saving = $state(false);
	let config = $state<OAuthConfigDto | null>(null);

	// Input drafts. Secret inputs stay blank unless the admin types a new value
	// (empty string = clear, null = leave unchanged).
	let googleClientIdInput = $state('');
	let googleSecretInput = $state('');
	let googleSecretClear = $state(false);
	let googleEnabledInput = $state(false);

	let appleClientIdInput = $state('');
	let appleTeamIdInput = $state('');
	let appleKeyIdInput = $state('');
	let applePrivateKeyInput = $state('');
	let applePrivateKeyClear = $state(false);
	let appleEnabledInput = $state(false);

	let callbackBaseUrlInput = $state('');
	let frontendCallbackPathInput = $state('/auth/oauth/callback');

	async function load() {
		loading = true;
		try {
			const res = await apiService.get<OAuthConfigDto>('/api/admin/oauth');
			const dto = res?.data;
			if (dto) {
				config = dto;
				googleEnabledInput = dto.googleEnabled;
				googleClientIdInput = dto.googleClientId ?? '';
				appleEnabledInput = dto.appleEnabled;
				appleClientIdInput = dto.appleClientId ?? '';
				appleTeamIdInput = dto.appleTeamId ?? '';
				appleKeyIdInput = dto.appleKeyId ?? '';
				callbackBaseUrlInput = dto.callbackBaseUrl ?? '';
				frontendCallbackPathInput = dto.frontendCallbackPath ?? '/auth/oauth/callback';
			}
		} catch (err) {
			toastStore.error('Load failed', 'Failed to load OAuth configuration');
			logger.error('Failed to load OAuth configuration', err);
		} finally {
			loading = false;
		}
	}

	async function save() {
		saving = true;
		try {
			const payload: Record<string, unknown> = {
				googleEnabled: googleEnabledInput,
				googleClientId: googleClientIdInput,
				appleEnabled: appleEnabledInput,
				appleClientId: appleClientIdInput,
				appleTeamId: appleTeamIdInput,
				appleKeyId: appleKeyIdInput,
				callbackBaseUrl: callbackBaseUrlInput,
				frontendCallbackPath: frontendCallbackPathInput
			};

			if (googleSecretClear) {
				payload.googleClientSecret = '';
			} else if (googleSecretInput) {
				payload.googleClientSecret = googleSecretInput;
			}

			if (applePrivateKeyClear) {
				payload.applePrivateKey = '';
			} else if (applePrivateKeyInput) {
				payload.applePrivateKey = applePrivateKeyInput;
			}

			await apiService.put('/api/admin/oauth', payload);
			toastStore.success('Saved', 'OAuth configuration saved. Restart the app for scheme changes to take effect.');
			googleSecretInput = '';
			applePrivateKeyInput = '';
			googleSecretClear = false;
			applePrivateKeyClear = false;
			await load();
		} catch (err) {
			toastStore.error('Save failed', 'Failed to save OAuth configuration');
			logger.error('Failed to save OAuth configuration', err);
		} finally {
			saving = false;
		}
	}

	onMount(load);
</script>

<svelte:head>
	<title>OAuth Providers — SailNexus</title>
</svelte:head>

<AdminPage
	title="OAuth providers"
	description="Configure Google and Apple Sign-in. Secrets are encrypted at rest via ASP.NET Data Protection. Changes take effect after the application restarts."
>
<div class="mx-auto max-w-3xl">
	{#if loading}
		<div class="flex items-center gap-2 text-gray-600"><Loader2 class="w-5 h-5 animate-spin" /> Loading…</div>
	{:else if config}
		<div class="space-y-8">
			<!-- Google -->
			<section class="rounded-xl border border-gray-200 dark:border-gray-700 p-5 bg-white dark:bg-neutral-900 shadow-sm">
				<header class="mb-4 flex items-center justify-between">
					<div class="flex items-center gap-3">
						<KeyRound class="w-5 h-5 text-ocean-600" />
						<h2 class="text-lg font-semibold">Google</h2>
						{#if config.googleSecretConfigured}
							<span class="inline-flex items-center gap-1 text-xs text-emerald-600"><CheckCircle2 class="w-4 h-4" /> secret stored</span>
						{:else}
							<span class="inline-flex items-center gap-1 text-xs text-gray-500"><XCircle class="w-4 h-4" /> no secret</span>
						{/if}
					</div>
					<label class="inline-flex items-center gap-2 text-sm">
						<input type="checkbox" bind:checked={googleEnabledInput} class="h-4 w-4" />
						<span>Enabled</span>
					</label>
				</header>
				<div class="grid grid-cols-1 gap-4">
					<label class="block">
						<span class="block text-sm font-medium mb-1">Client ID</span>
						<input type="text" bind:value={googleClientIdInput}
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2"
							placeholder="123456789-abc.apps.googleusercontent.com" />
					</label>
					<label class="block">
						<span class="block text-sm font-medium mb-1">Client Secret
							<span class="text-xs text-gray-500 ml-2">(leave blank to keep current)</span>
						</span>
						<input type="password" bind:value={googleSecretInput}
							disabled={googleSecretClear}
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2"
							placeholder="•••••••••••••" autocomplete="new-password" />
						{#if config.googleSecretConfigured}
							<label class="mt-2 inline-flex items-center gap-2 text-xs text-red-600">
								<input type="checkbox" bind:checked={googleSecretClear} /> Clear stored secret
							</label>
						{/if}
					</label>
				</div>
			</section>

			<!-- Apple -->
			<section class="rounded-xl border border-gray-200 dark:border-gray-700 p-5 bg-white dark:bg-neutral-900 shadow-sm">
				<header class="mb-4 flex items-center justify-between">
					<div class="flex items-center gap-3">
						<KeyRound class="w-5 h-5 text-gray-900 dark:text-gray-100" />
						<h2 class="text-lg font-semibold">Apple</h2>
						{#if config.applePrivateKeyConfigured}
							<span class="inline-flex items-center gap-1 text-xs text-emerald-600"><CheckCircle2 class="w-4 h-4" /> key stored</span>
						{:else}
							<span class="inline-flex items-center gap-1 text-xs text-gray-500"><XCircle class="w-4 h-4" /> no key</span>
						{/if}
					</div>
					<label class="inline-flex items-center gap-2 text-sm">
						<input type="checkbox" bind:checked={appleEnabledInput} class="h-4 w-4" />
						<span>Enabled</span>
					</label>
				</header>
				<div class="grid grid-cols-1 gap-4 sm:grid-cols-2">
					<label class="block sm:col-span-2">
						<span class="block text-sm font-medium mb-1">Services ID (Client ID)</span>
						<input type="text" bind:value={appleClientIdInput}
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2"
							placeholder="com.sailnexus.signinwithapple" />
					</label>
					<label class="block">
						<span class="block text-sm font-medium mb-1">Team ID</span>
						<input type="text" bind:value={appleTeamIdInput}
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2"
							placeholder="ABCDE12345" />
					</label>
					<label class="block">
						<span class="block text-sm font-medium mb-1">Key ID</span>
						<input type="text" bind:value={appleKeyIdInput}
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2"
							placeholder="XYZ123ABCD" />
					</label>
					<label class="block sm:col-span-2">
						<span class="block text-sm font-medium mb-1">Private Key (.p8 PEM)
							<span class="text-xs text-gray-500 ml-2">(paste full PEM contents — leave blank to keep current)</span>
						</span>
						<textarea bind:value={applePrivateKeyInput}
							disabled={applePrivateKeyClear}
							rows="6"
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2 font-mono text-xs"
							placeholder="-----BEGIN PRIVATE KEY-----&#10;…&#10;-----END PRIVATE KEY-----"></textarea>
						{#if config.applePrivateKeyConfigured}
							<label class="mt-2 inline-flex items-center gap-2 text-xs text-red-600">
								<input type="checkbox" bind:checked={applePrivateKeyClear} /> Clear stored private key
							</label>
						{/if}
					</label>
				</div>
			</section>

			<!-- Shared -->
			<section class="rounded-xl border border-gray-200 dark:border-gray-700 p-5 bg-white dark:bg-neutral-900 shadow-sm">
				<h2 class="text-lg font-semibold mb-4">Redirect URLs</h2>
				<div class="grid grid-cols-1 gap-4">
					<label class="block">
						<span class="block text-sm font-medium mb-1">Callback Base URL</span>
						<input type="text" bind:value={callbackBaseUrlInput}
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2"
							placeholder="https://sailnexus.com" />
						<span class="mt-1 block text-xs text-gray-500">
							Must match the Authorized Redirect URIs registered in Google Cloud Console and Apple Developer.
						</span>
					</label>
					<label class="block">
						<span class="block text-sm font-medium mb-1">Frontend Callback Path</span>
						<input type="text" bind:value={frontendCallbackPathInput}
							class="w-full rounded border border-gray-300 dark:border-gray-600 bg-white dark:bg-neutral-800 px-3 py-2"
							placeholder="/auth/oauth/callback" />
					</label>
				</div>
			</section>

			<div class="flex justify-end">
				<button type="button" onclick={save} disabled={saving}
					class="inline-flex items-center gap-2 bg-ocean-600 hover:bg-ocean-700 text-white font-medium px-4 py-2 rounded-lg disabled:opacity-50">
					{#if saving}<Loader2 class="w-4 h-4 animate-spin" />{:else}<Save class="w-4 h-4" />{/if}
					Save
				</button>
			</div>
		</div>
	{/if}
</div>
</AdminPage>
