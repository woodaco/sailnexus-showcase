<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import * as Alert from '$lib/components/ui/alert';
	import { AlertTriangle } from '@lucide/svelte';

	interface Props {
		disableCode: string;
		error: string | null;
	}
	let { disableCode = $bindable(), error }: Props = $props();
</script>

<div class="space-y-6">
	<Alert.Root variant="destructive" data-testid="disable-warning">
		<AlertTriangle class="h-4 w-4" />
		<Alert.Title>Disable Two-Factor Authentication?</Alert.Title>
		<Alert.Description>
			This will make your account less secure. You'll need to enter a code from your authenticator app or a recovery code to confirm.
		</Alert.Description>
	</Alert.Root>

	<div class="space-y-4">
		<div>
			<Label for="disable-code">Enter verification code or recovery code</Label>
			<Input
				id="disable-code"
				type="text"
				maxlength={11}
				placeholder="000000 or XXXXX-XXXXX"
				bind:value={disableCode}
				class="font-mono text-center text-lg tracking-widest"
				data-testid="verification-code-input"
			/>
			<p class="text-xs text-muted-foreground mt-1">
				Enter the 6-digit code from your authenticator app or a recovery code
			</p>
		</div>

		{#if error}
			<Alert.Root variant="destructive">
				<AlertTriangle class="h-4 w-4" />
				<Alert.Description>{error}</Alert.Description>
			</Alert.Root>
		{/if}
	</div>
</div>
