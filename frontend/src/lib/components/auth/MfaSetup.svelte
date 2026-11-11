<script lang="ts">
	import { onMount } from 'svelte';
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent, CardHeader, CardTitle, CardDescription, CardFooter } from '$lib/components/ui/card';
	import * as Alert from '$lib/components/ui/alert';
	import { Shield, AlertTriangle, Loader2, RefreshCw } from '@lucide/svelte';
	import { authService } from '$lib/services/authService';
	import { apiService } from '$lib/services/apiService';
	import { notifications } from '$lib/stores/toastStore.svelte';
	import { logger } from '$lib/utils/logger';

	const log = logger.scoped('MfaSetup');
	import type {
		MfaSetupResponse,
		MfaStatusResponse,
		EnableMfaResponse,
		GenerateRecoveryCodesResponse
	} from '$lib/types/mfa';
	import MfaStatusView from './mfa/MfaStatusView.svelte';
	import MfaSetupView from './mfa/MfaSetupView.svelte';
	import MfaRecoveryCodesView from './mfa/MfaRecoveryCodesView.svelte';
	import MfaDisableView from './mfa/MfaDisableView.svelte';

	interface Props {
		onMfaEnabled?: () => void;
		onMfaDisabled?: () => void;
	}
	let { onMfaEnabled, onMfaDisabled }: Props = $props();

	// State
	let isLoading = $state(false);
	let mfaStatus = $state<MfaStatusResponse | null>(null);
	let setupData = $state<MfaSetupResponse | null>(null);
	let verificationCode = $state('');
	let disableCode = $state('');
	let recoveryCodes = $state<string[]>([]);
	let showRecoveryCodes = $state(false);
	let copiedCode = $state<string | null>(null);
	let copiedAllCodes = $state(false);
	let showManualKey = $state(true);
	let error = $state<string | null>(null);
	let step = $state<'status' | 'setup' | 'verify' | 'recovery' | 'disable'>('status');
	// Regenerate-recovery-codes confirmation modal. Generating new codes
	// invalidates every existing recovery code, so we gate the destructive
	// action behind an explicit confirm step.
	let showRegenerateConfirm = $state(false);

	// Trusted devices state
	interface TrustedDevice {
		id: string;
		name: string;
		lastUsed: string;
		browser: string;
	}
	let trustedDevices = $state<TrustedDevice[]>([]);
	let showTrustedDevices = $state(false);
	let isLoadingDevices = $state(false);

	onMount(() => {
		loadMfaStatus();
	});

	// E2E test hook
	if (typeof window !== 'undefined') {
		(window as unknown as { __e2eMfa?: Record<string, unknown> }).__e2eMfa = {
			getStatus: () => mfaStatus ? (mfaStatus.isEnabled ? 'Enabled' : 'Disabled') : null,
			getRaw: () => mfaStatus,
			isLoading: () => isLoading,
			getStep: () => step,
			getError: () => error,
			reload: async () => { await loadMfaStatus(); },
			setStep: (s: typeof step) => { step = s; },
			getRecoveryCodes: () => recoveryCodes,
			getSetupData: () => setupData
		};
	}

	async function loadMfaStatus() {
		isLoading = true;
		error = null;
		try {
			const response = await authService.getMfaStatus();
			if (response.success && response.data) {
				const data = response.data;
				mfaStatus = {
					isEnabled: data.isEnabled ?? false,
					enabledAt: data.enabledAt,
					lastUsedAt: data.lastUsedAt,
					remainingRecoveryCodes: data.remainingRecoveryCodes ?? 0
				};
				step = 'status';
			} else {
				mfaStatus = { isEnabled: false, remainingRecoveryCodes: 0 };
				step = 'status';
			}
		} catch (err) {
			log.error('Failed to load MFA status', err);
			mfaStatus = { isEnabled: false, remainingRecoveryCodes: 0 };
			step = 'status';
		} finally {
			isLoading = false;
		}
	}

	async function startSetup() {
		isLoading = true;
		error = null;
		try {
			const response = await authService.getMfaSetup();
			if (response.success && response.data) {
				setupData = {
					qrCodeUri: response.data.qrCodeUri ?? '',
					manualEntryKey: response.data.manualEntryKey ?? ''
				};
				step = 'setup';
			} else {
				error = response.error || 'Failed to get MFA setup data';
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to get MFA setup data';
		} finally {
			isLoading = false;
		}
	}

	async function verifyAndEnable() {
		if (!verificationCode || verificationCode.length !== 6) {
			error = 'Please enter a valid 6-digit code';
			return;
		}
		isLoading = true;
		error = null;
		try {
			const response = await authService.enableMfa(verificationCode);
			if (response.success && response.data) {
				recoveryCodes = response.data.recoveryCodes ?? [];
				step = 'recovery';
				notifications.add({
					type: 'success',
					title: 'MFA Enabled',
					message: 'Two-factor authentication has been enabled for your account',
					duration: 5000
				});
				onMfaEnabled?.();
			} else {
				error = response.error || 'Failed to enable MFA. Please check your code and try again.';
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to enable MFA';
		} finally {
			isLoading = false;
		}
	}

	async function disableMfa() {
		if (!disableCode || disableCode.trim().length === 0) {
			error = 'Please enter a verification code or recovery code';
			return;
		}
		const isValidTotp = /^\d{6}$/.test(disableCode);
		const isValidRecovery = /^\d{5}-\d{5}$/.test(disableCode);
		if (!isValidTotp && !isValidRecovery) {
			error = 'Please enter a valid 6-digit code or recovery code';
			return;
		}

		isLoading = true;
		error = null;
		try {
			const response = await authService.disableMfa(disableCode);
			if (response.success) {
				mfaStatus = { isEnabled: false, remainingRecoveryCodes: 0 };
				step = 'status';
				disableCode = '';
				notifications.add({
					type: 'success',
					title: 'MFA Disabled',
					message: 'Two-factor authentication has been disabled for your account',
					duration: 5000
				});
				onMfaDisabled?.();
			} else {
				error = response.error || 'Failed to disable MFA. Please check your code and try again.';
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to disable MFA';
		} finally {
			isLoading = false;
		}
	}

	async function regenerateRecoveryCodes() {
		isLoading = true;
		error = null;
		try {
			const response = await authService.generateRecoveryCodes();
			if (response.success && response.data) {
				recoveryCodes = response.data.recoveryCodes ?? [];
				showRecoveryCodes = true;
				notifications.add({
					type: 'success',
					title: 'Recovery Codes Generated',
					message: 'New recovery codes have been generated. Please save them securely.',
					duration: 5000
				});
				await loadMfaStatus();
			} else {
				error = response.error || 'Failed to generate recovery codes';
			}
		} catch (err) {
			error = err instanceof Error ? err.message : 'Failed to generate recovery codes';
		} finally {
			isLoading = false;
		}
	}

	function copyToClipboard(text: string, codeId?: string) {
		navigator.clipboard.writeText(text).then(() => {
			if (codeId) {
				copiedCode = codeId;
				setTimeout(() => copiedCode = null, 2000);
			}
		});
	}

	function copyAllCodes() {
		const codesText = recoveryCodes.join('\n');
		navigator.clipboard.writeText(codesText).then(() => {
			copiedAllCodes = true;
			setTimeout(() => copiedAllCodes = false, 2000);
			notifications.add({
				type: 'success',
				title: 'Copied',
				message: 'All recovery codes copied to clipboard',
				duration: 3000
			});
		});
	}

	function downloadCodes() {
		const codesText = `SailNexus Recovery Codes\n${'='.repeat(30)}\n\nThese codes can be used to access your account if you lose your authenticator device.\nEach code can only be used once.\n\n${recoveryCodes.join('\n')}\n\nGenerated: ${new Date().toISOString()}`;
		const blob = new Blob([codesText], { type: 'text/plain' });
		const url = URL.createObjectURL(blob);
		const a = document.createElement('a');
		a.href = url;
		a.download = 'sailnexus-recovery-codes.txt';
		document.body.appendChild(a);
		a.click();
		document.body.removeChild(a);
		URL.revokeObjectURL(url);
	}

	function finishSetup() {
		recoveryCodes = [];
		verificationCode = '';
		loadMfaStatus();
	}

	function cancelSetup() {
		setupData = null;
		verificationCode = '';
		step = 'status';
		error = null;
	}

	async function loadTrustedDevices() {
		isLoadingDevices = true;
		try {
			const response = await apiService.get<{ devices: TrustedDevice[] }>('/api/mfa/trusted-devices');
			if (response.success && response.data) {
				const raw = response.data as unknown;
				if (Array.isArray(raw)) {
					trustedDevices = raw as TrustedDevice[];
				} else if (raw && typeof raw === 'object' && 'devices' in raw) {
					trustedDevices = (raw as { devices: TrustedDevice[] }).devices ?? [];
				} else {
					trustedDevices = [];
				}
			}
		} catch (err) {
			log.error('Failed to load trusted devices', err);
			trustedDevices = [];
		} finally {
			isLoadingDevices = false;
			showTrustedDevices = true;
		}
	}

	async function revokeDevice(deviceId: string) {
		try {
			const response = await apiService.request<{ message: string }>(`/api/mfa/trusted-devices/${deviceId}`, {
				method: 'DELETE'
			});
			if (response.success) {
				trustedDevices = trustedDevices.filter(d => d.id !== deviceId);
				notifications.add({
					type: 'success',
					title: 'Device Revoked',
					message: 'The trusted device has been removed.',
					duration: 3000
				});
			} else {
				error = 'Failed to revoke device. Please try again.';
			}
		} catch (err) {
			log.error('Failed to revoke trusted device', err, { deviceId });
			error = 'Failed to revoke device. Please try again.';
		}
	}

	function copyManualKey() {
		if (!setupData) return;
		copyToClipboard(setupData.manualEntryKey, 'manual-key');
		notifications.add({ type: 'success', title: 'Copied', message: 'Manual entry key copied to clipboard', duration: 2000 });
	}

	function closeRegeneratedCodes() {
		showRecoveryCodes = false;
		recoveryCodes = [];
	}
</script>

<Card class="w-full max-w-2xl">
	<CardHeader>
		<div class="flex items-center gap-3">
			<div class="p-2 bg-primary/10 rounded-lg">
				<Shield class="h-6 w-6 text-primary" />
			</div>
			<div>
				<CardTitle>Two-Factor Authentication</CardTitle>
				<CardDescription>
					Add an extra layer of security to your account
				</CardDescription>
			</div>
		</div>
	</CardHeader>

	<CardContent class="space-y-6">
		{#if isLoading && !setupData && !recoveryCodes.length}
			<div class="flex items-center justify-center py-8">
				<Loader2 class="h-8 w-8 animate-spin text-muted-foreground" />
			</div>
		{:else if error && step !== 'setup' && step !== 'verify' && step !== 'disable'}
			<Alert.Root variant="destructive">
				<AlertTriangle class="h-4 w-4" />
				<Alert.Title>Error</Alert.Title>
				<Alert.Description>{error}</Alert.Description>
			</Alert.Root>
			<Button variant="outline" onclick={loadMfaStatus} data-testid="retry-setup">
				<RefreshCw class="h-4 w-4 mr-2" />
				Try Again
			</Button>
		{/if}

		{#if step === 'status' && mfaStatus}
			<MfaStatusView
				{mfaStatus}
				{isLoading}
				{showRecoveryCodes}
				{recoveryCodes}
				{copiedCode}
				{copiedAllCodes}
				{showTrustedDevices}
				{trustedDevices}
				{isLoadingDevices}
				onRegenerateRecoveryCodes={() => { showRegenerateConfirm = true; }}
				onCopyCode={copyToClipboard}
				onCopyAllCodes={copyAllCodes}
				onDownloadCodes={downloadCodes}
				onCloseRegeneratedCodes={closeRegeneratedCodes}
				onLoadTrustedDevices={loadTrustedDevices}
				onRevokeDevice={revokeDevice}
				onStartDisable={() => { step = 'disable'; error = null; }}
				onStartSetup={startSetup}
			/>
		{/if}

		{#if step === 'setup' && setupData}
			<MfaSetupView
				{setupData}
				bind:verificationCode
				{showManualKey}
				{copiedCode}
				{error}
				onCopyManualKey={copyManualKey}
				onToggleManualKey={() => showManualKey = !showManualKey}
			/>
		{/if}

		{#if step === 'recovery' && recoveryCodes.length > 0}
			<MfaRecoveryCodesView
				{recoveryCodes}
				{copiedCode}
				{copiedAllCodes}
				onCopyCode={copyToClipboard}
				onCopyAllCodes={copyAllCodes}
				onDownloadCodes={downloadCodes}
			/>
		{/if}

		{#if step === 'disable'}
			<MfaDisableView bind:disableCode {error} />
		{/if}
	</CardContent>

	<CardFooter class="flex justify-end gap-2">
		{#if step === 'setup'}
			<Button variant="outline" onclick={cancelSetup} data-testid="cancel-setup">Cancel</Button>
			<Button onclick={verifyAndEnable} disabled={isLoading || verificationCode.length !== 6} data-testid="verify-and-enable">
				{#if isLoading}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{/if}
				Verify and Enable
			</Button>
		{:else if step === 'recovery'}
			<Button onclick={finishSetup}>I've Saved My Codes</Button>
		{:else if step === 'disable'}
			<Button variant="outline" onclick={() => { step = 'status'; disableCode = ''; error = null; }}>Cancel</Button>
			<Button
				variant="destructive"
				onclick={disableMfa}
				disabled={isLoading || (!(/^\d{6}$/.test(disableCode)) && !(/^\d{5}-\d{5}$/.test(disableCode)))}
				data-testid="confirm-action"
			>
				{#if isLoading}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{/if}
				Disable 2FA
			</Button>
		{/if}
	</CardFooter>
</Card>

{#if showRegenerateConfirm}
	<!-- Regenerate-recovery-codes confirmation modal.
	     Confirming runs regenerateRecoveryCodes() which invalidates every
	     existing code and renders the new ones in MfaStatusView. -->
	<div
		role="dialog"
		aria-modal="true"
		aria-labelledby="regenerate-confirm-title"
		class="fixed inset-0 z-50 flex items-center justify-center bg-black/50 p-4"
	>
		<div class="bg-card rounded-lg shadow-lg max-w-md w-full p-6 space-y-4">
			<h3 id="regenerate-confirm-title" class="text-lg font-semibold">
				Generate new recovery codes?
			</h3>
			<p class="text-sm text-muted-foreground">
				This will invalidate all your existing recovery codes. Make sure to save
				the new codes in a safe place — old codes can no longer be used to access
				your account.
			</p>
			<div class="flex justify-end gap-2">
				<Button
					variant="outline"
					onclick={() => { showRegenerateConfirm = false; }}
					disabled={isLoading}
				>
					Cancel
				</Button>
				<Button
					data-testid="confirm-generate-codes"
					onclick={async () => {
						showRegenerateConfirm = false;
						await regenerateRecoveryCodes();
					}}
					disabled={isLoading}
				>
					{#if isLoading}
						<Loader2 class="h-4 w-4 mr-2 animate-spin" />
					{/if}
					Confirm
				</Button>
			</div>
		</div>
	</div>
{/if}
