<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Separator } from '$lib/components/ui/separator';
	import * as Alert from '$lib/components/ui/alert';
	import { AlertTriangle, Eye, EyeOff, Copy, Check } from '@lucide/svelte';
	import type { MfaSetupResponse } from '$lib/types/mfa';

	interface Props {
		setupData: MfaSetupResponse;
		verificationCode: string;
		showManualKey: boolean;
		copiedCode: string | null;
		error: string | null;
		onCopyManualKey: () => void;
		onToggleManualKey: () => void;
	}
	let {
		setupData,
		verificationCode = $bindable(),
		showManualKey,
		copiedCode,
		error,
		onCopyManualKey,
		onToggleManualKey
	}: Props = $props();
</script>

<div class="space-y-6" data-testid="mfa-setup-wizard">
	<div class="p-4 bg-blue-50 dark:bg-blue-900/20 rounded-lg" data-testid="setup-steps">
		<p class="font-medium text-blue-900 dark:text-blue-100 mb-2">Follow these steps:</p>
		<ul class="text-sm text-blue-700 dark:text-blue-300 space-y-1">
			<li>1. Install authenticator app (Google Authenticator, Authy, 1Password)</li>
			<li>2. Scan QR code or enter key manually</li>
			<li>3. Verify with code from your authenticator app</li>
		</ul>
	</div>

	<div class="text-center space-y-4">
		<h3 class="text-lg font-medium">Scan QR Code</h3>
		<p class="text-sm text-muted-foreground">
			Scan this QR code with your authenticator app (Google Authenticator, Authy, 1Password, etc.)
		</p>

		<div class="flex justify-center p-4 bg-card rounded-lg inline-block mx-auto">
			{#if setupData.qrCodeUri}
				<img src={setupData.qrCodeUri} alt="MFA QR Code" class="w-48 h-48" />
			{:else}
				<div class="w-48 h-48 flex items-center justify-center bg-gray-100 rounded">
					<p class="text-sm text-muted-foreground">QR Code unavailable</p>
				</div>
			{/if}
		</div>
	</div>

	<Separator />

	<div class="space-y-3">
		<button
			type="button"
			class="flex items-center gap-2 text-sm text-muted-foreground hover:text-foreground transition-colors"
			onclick={onToggleManualKey}
			data-testid="toggle-manual-key"
		>
			{#if showManualKey}
				<EyeOff class="h-4 w-4" />
				Hide manual entry key
			{:else}
				<Eye class="h-4 w-4" />
				Can't scan? Enter key manually
			{/if}
		</button>

		{#if showManualKey}
			<div class="p-4 bg-muted/50 rounded-lg space-y-2">
				<Label>Manual Entry Key</Label>
				<div class="flex items-center gap-2">
					<code class="flex-1 p-2 bg-background rounded border font-mono text-sm break-all">
						{setupData.manualEntryKey}
					</code>
					<Button variant="outline" size="icon" data-testid="copy-manual-key" onclick={onCopyManualKey}>
						{#if copiedCode === 'manual-key'}
							<Check class="h-4 w-4 text-green-500" />
						{:else}
							<Copy class="h-4 w-4" />
						{/if}
					</Button>
				</div>
			</div>
		{/if}
	</div>

	<Separator />

	<div class="space-y-4">
		<div>
			<Label for="verification-code">Enter verification code</Label>
			<p class="text-sm text-muted-foreground mb-2">
				Enter the 6-digit code from your authenticator app to verify setup
			</p>
			<Input
				id="verification-code"
				type="text"
				inputmode="numeric"
				pattern="[0-9]*"
				maxlength={6}
				placeholder="000000"
				bind:value={verificationCode}
				class="font-mono text-center text-lg tracking-widest"
			/>
		</div>

		{#if error}
			<Alert.Root variant="destructive">
				<AlertTriangle class="h-4 w-4" />
				<Alert.Description>{error}</Alert.Description>
			</Alert.Root>
		{/if}
	</div>
</div>
