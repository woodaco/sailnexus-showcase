<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Check, Copy, AlertTriangle, Download } from '@lucide/svelte';

	interface Props {
		recoveryCodes: string[];
		copiedCode: string | null;
		copiedAllCodes: boolean;
		onCopyCode: (text: string, codeId: string) => void;
		onCopyAllCodes: () => void;
		onDownloadCodes: () => void;
	}
	let { recoveryCodes, copiedCode, copiedAllCodes, onCopyCode, onCopyAllCodes, onDownloadCodes }: Props = $props();
</script>

<div class="space-y-6">
	<div class="p-4 bg-green-50 dark:bg-green-900/20 border border-green-200 dark:border-green-800 rounded-lg text-center" data-testid="mfa-enabled-confirmation">
		<div class="flex items-center justify-center gap-2 text-green-700 dark:text-green-400">
			<Check class="h-5 w-5" />
			<span class="font-medium">MFA Enabled</span>
		</div>
		<p class="text-sm text-green-600 dark:text-green-300 mt-1">Two-factor authentication is now active on your account.</p>
	</div>

	<div class="p-4 border border-yellow-500/50 bg-yellow-50 dark:bg-yellow-900/20 rounded-lg">
		<div class="flex items-center gap-2 text-yellow-700 dark:text-yellow-400 mb-2">
			<AlertTriangle class="h-5 w-5" />
			<span class="font-medium">Save Your Recovery Codes</span>
		</div>
		<p class="text-sm text-yellow-600 dark:text-yellow-300">
			These codes can be used to access your account if you lose your authenticator device.
			Each code can only be used once. Store them in a safe place - they won't be shown again.
		</p>
	</div>

	<div class="grid grid-cols-2 gap-2">
		{#each recoveryCodes as code, i}
			<button
				type="button"
				class="flex items-center justify-between p-3 bg-muted/50 rounded-lg border font-mono text-sm hover:bg-muted transition-colors"
				onclick={() => onCopyCode(code, `code-${i}`)}
			>
				<span>{code}</span>
				{#if copiedCode === `code-${i}`}
					<Check class="h-4 w-4 text-green-500" />
				{:else}
					<Copy class="h-4 w-4 text-muted-foreground" />
				{/if}
			</button>
		{/each}
	</div>

	<div class="flex gap-2" data-testid="recovery-codes-actions">
		<Button variant="outline" onclick={onCopyAllCodes} data-testid="copy-all-codes">
			{#if copiedAllCodes}
				<Check class="h-4 w-4 mr-2 text-green-500" />
				Copied!
			{:else}
				<Copy class="h-4 w-4 mr-2" />
				Copy All Codes
			{/if}
		</Button>
		<Button variant="outline" onclick={onDownloadCodes} data-testid="download-codes">
			<Download class="h-4 w-4 mr-2" />
			Download as File
		</Button>
	</div>
</div>
