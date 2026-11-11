<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Separator } from '$lib/components/ui/separator';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import {
		Shield,
		Smartphone,
		Key,
		Copy,
		Check,
		AlertTriangle,
		Loader2,
		RefreshCw,
		Download,
		Monitor,
		Trash2
	} from '@lucide/svelte';
	import { formatDateTime } from '$lib/utils/dateUtils';
	import type { MfaStatusResponse } from '$lib/types/mfa';

	interface TrustedDevice {
		id: string;
		name: string;
		lastUsed: string;
		browser: string;
	}

	interface Props {
		mfaStatus: MfaStatusResponse;
		isLoading: boolean;
		showRecoveryCodes: boolean;
		recoveryCodes: string[];
		copiedCode: string | null;
		copiedAllCodes: boolean;
		showTrustedDevices: boolean;
		trustedDevices: TrustedDevice[];
		isLoadingDevices: boolean;
		onRegenerateRecoveryCodes: () => void;
		onCopyCode: (text: string, codeId: string) => void;
		onCopyAllCodes: () => void;
		onDownloadCodes: () => void;
		onCloseRegeneratedCodes: () => void;
		onLoadTrustedDevices: () => void;
		onRevokeDevice: (id: string) => void;
		onStartDisable: () => void;
		onStartSetup: () => void;
	}
	let {
		mfaStatus,
		isLoading,
		showRecoveryCodes,
		recoveryCodes,
		copiedCode,
		copiedAllCodes,
		showTrustedDevices,
		trustedDevices,
		isLoadingDevices,
		onRegenerateRecoveryCodes,
		onCopyCode,
		onCopyAllCodes,
		onDownloadCodes,
		onCloseRegeneratedCodes,
		onLoadTrustedDevices,
		onRevokeDevice,
		onStartDisable,
		onStartSetup
	}: Props = $props();

	const formatDate = (dateString?: string) => dateString ? formatDateTime(dateString) : 'Never';
</script>

<div class="space-y-4">
	<div class="flex items-center justify-between p-4 bg-muted/50 rounded-lg" data-testid="mfa-status">
		<div class="flex items-center gap-3">
			<div class={`p-2 rounded-full ${mfaStatus.isEnabled ? 'bg-green-100 dark:bg-green-900/30' : 'bg-yellow-100 dark:bg-yellow-900/30'}`}>
				<Shield class={`h-5 w-5 ${mfaStatus.isEnabled ? 'text-green-600 dark:text-green-400' : 'text-yellow-600 dark:text-yellow-400'}`} />
			</div>
			<div>
				<p class="font-medium">Two-Factor Authentication</p>
				<p class="text-sm text-muted-foreground">
					{mfaStatus.isEnabled ? 'Your account is protected with 2FA' : 'Not enabled'}
				</p>
			</div>
		</div>
		<Badge variant={mfaStatus.isEnabled ? 'default' : 'secondary'}>
			{mfaStatus.isEnabled ? 'Enabled' : 'Disabled'}
		</Badge>
	</div>

	{#if mfaStatus.isEnabled}
		<div class="grid grid-cols-2 gap-4 text-sm">
			<div class="p-3 bg-muted/30 rounded-lg">
				<p class="text-muted-foreground">Enabled</p>
				<p class="font-medium">{formatDate(mfaStatus.enabledAt)}</p>
			</div>
			<div class="p-3 bg-muted/30 rounded-lg">
				<p class="text-muted-foreground">Last Used</p>
				<p class="font-medium">{formatDate(mfaStatus.lastUsedAt)}</p>
			</div>
		</div>

		<div class="p-4 border rounded-lg space-y-3">
			<div class="flex items-center justify-between">
				<div class="flex items-center gap-2">
					<Key class="h-4 w-4 text-muted-foreground" />
					<span class="font-medium">Recovery Codes</span>
				</div>
				<Badge variant={mfaStatus.remainingRecoveryCodes > 3 ? 'secondary' : 'destructive'}>
					{mfaStatus.remainingRecoveryCodes} remaining
				</Badge>
			</div>
			{#if mfaStatus.remainingRecoveryCodes <= 3}
				<p class="text-sm text-yellow-600 dark:text-yellow-400" data-testid="low-codes-warning">
					You're running low on recovery codes. Consider generating new ones.
				</p>
			{/if}
			<Button variant="outline" size="sm" onclick={onRegenerateRecoveryCodes} disabled={isLoading}>
				{#if isLoading}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{:else}
					<RefreshCw class="h-4 w-4 mr-2" />
				{/if}
				Generate New Codes
			</Button>
		</div>

		{#if showRecoveryCodes && recoveryCodes.length > 0}
			<div class="p-4 border border-yellow-500/50 bg-yellow-50 dark:bg-yellow-900/20 rounded-lg space-y-4" data-testid="old-codes-warning">
				<div class="flex items-center gap-2 text-yellow-700 dark:text-yellow-400">
					<AlertTriangle class="h-5 w-5" />
					<span class="font-medium">Save Your Recovery Codes</span>
				</div>
				<p class="text-sm text-yellow-600 dark:text-yellow-300">
					These codes will only be shown once. Store them in a safe place.
				</p>
				<div class="grid grid-cols-2 gap-2">
					{#each recoveryCodes as code, i}
						<button
							type="button"
							aria-label="Copy recovery code {code} to clipboard"
							class="flex items-center justify-between p-2 bg-card dark:bg-gray-800 rounded border font-mono text-sm hover:bg-gray-50 dark:hover:bg-gray-700 transition-colors"
							onclick={() => onCopyCode(code, `regen-${i}`)}
						>
							<span>{code}</span>
							{#if copiedCode === `regen-${i}`}
								<Check class="h-4 w-4 text-green-500" />
							{:else}
								<Copy class="h-4 w-4 text-muted-foreground" />
							{/if}
						</button>
					{/each}
				</div>
				<div class="flex gap-2" data-testid="recovery-codes-actions">
					<Button variant="outline" size="sm" onclick={onCopyAllCodes} data-testid="copy-all-codes">
						{#if copiedAllCodes}
							<Check class="h-4 w-4 mr-2 text-green-500" />
							Copied!
						{:else}
							<Copy class="h-4 w-4 mr-2" />
							Copy All
						{/if}
					</Button>
					<Button variant="outline" size="sm" onclick={onDownloadCodes} data-testid="download-codes">
						<Download class="h-4 w-4 mr-2" />
						Download
					</Button>
					<Button variant="ghost" size="sm" onclick={onCloseRegeneratedCodes}>
						Done
					</Button>
				</div>
			</div>
		{/if}

		<Separator />

		<!-- Trusted Devices Section -->
		<div class="pt-2 space-y-3">
			<div class="flex items-center justify-between">
				<div class="flex items-center gap-2">
					<Monitor class="h-4 w-4 text-muted-foreground" />
					<span class="font-medium">Trusted Devices</span>
				</div>
				<Button variant="outline" size="sm" onclick={onLoadTrustedDevices} disabled={isLoadingDevices}>
					{#if isLoadingDevices}
						<Loader2 class="h-4 w-4 mr-2 animate-spin" />
					{/if}
					Manage trusted devices
				</Button>
			</div>

			{#if showTrustedDevices}
				<div data-testid="trusted-devices-list" class="space-y-2">
					{#if trustedDevices.length === 0}
						<p class="text-sm text-muted-foreground">No trusted devices found.</p>
					{:else}
						{#each trustedDevices as device}
							<div class="flex items-center justify-between p-3 bg-muted/50 rounded-lg border" data-testid="device-item">
								<div class="flex items-center gap-3">
									<Monitor class="h-4 w-4 text-muted-foreground" />
									<div>
										<p class="text-sm font-medium">{device.name || device.browser || 'Unknown Device'}</p>
										<p class="text-xs text-muted-foreground">Last used: {device.lastUsed ? new Date(device.lastUsed).toLocaleDateString() : 'Unknown'}</p>
									</div>
								</div>
								<Button variant="ghost" size="sm" onclick={() => onRevokeDevice(device.id)}>
									<Trash2 class="h-4 w-4 text-destructive" />
									Revoke
								</Button>
							</div>
						{/each}
					{/if}
				</div>
			{/if}
		</div>

		<Separator />

		<div class="pt-2">
			<Button variant="destructive" onclick={onStartDisable} data-testid="disable-mfa">
				Disable Two-Factor Authentication
			</Button>
		</div>
	{:else}
		<div class="space-y-4">
			<div class="p-4 bg-blue-50 dark:bg-blue-900/20 border border-blue-200 dark:border-blue-800 rounded-lg" data-testid="mfa-recommendation">
				<h4 class="font-medium text-blue-900 dark:text-blue-100 mb-2">Why enable 2FA?</h4>
				<ul class="text-sm text-blue-700 dark:text-blue-300 space-y-1">
					<li>* Protects your account even if your password is compromised</li>
					<li>* Prevents unauthorized access to your saved searches and alerts</li>
					<li>* Required for access to sensitive account settings</li>
				</ul>
			</div>

			<Button onclick={onStartSetup} disabled={isLoading} data-testid="enable-mfa">
				{#if isLoading}
					<Loader2 class="h-4 w-4 mr-2 animate-spin" />
				{:else}
					<Smartphone class="h-4 w-4 mr-2" />
				{/if}
				Set Up Two-Factor Authentication
			</Button>
		</div>
	{/if}
</div>
