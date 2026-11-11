<script lang="ts">
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Switch } from '$lib/components/ui/switch';
	import { Button } from '$lib/components/ui/button';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Input } from '$lib/components/ui/input';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { AlertCircle, CheckCircle, History, RotateCcw } from '@lucide/svelte';
	import type { FeatureFlagSnapshot } from '$lib/services/featureFlagService';
	import type { FeatureFlagKey, FeatureFlagValue } from '$lib/featureFlags/keys';

	interface Props {
		flag: FeatureFlagSnapshot;
		parentDisabled?: boolean;
		onSave: (
			name: FeatureFlagKey,
			value: FeatureFlagValue,
			reason: string | null
		) => Promise<void>;
		onReset: (name: FeatureFlagKey, reason: string | null) => Promise<void>;
		onShowHistory: (name: FeatureFlagKey) => void;
	}

	let { flag, parentDisabled = false, onSave, onReset, onShowHistory }: Props = $props();

	// svelte-ignore state_referenced_locally
	let pendingValue = $state<FeatureFlagValue>(flag.currentValue);
	let pendingReason = $state('');
	let busy = $state(false);
	let error = $state<string | null>(null);

	$effect(() => {
		pendingValue = flag.currentValue;
	});

	const isBool = $derived(flag.kind === 'Bool');
	const isString = $derived(flag.kind === 'String');
	const hasPendingChange = $derived(
		isBool
			? pendingValue !== flag.currentValue
			: normalize(pendingValue) !== normalize(flag.currentValue)
	);

	function normalize(value: FeatureFlagValue): string {
		if (value === null || value === undefined) return '';
		if (typeof value === 'boolean') return value ? 'true' : 'false';
		return value.trim();
	}

	async function save() {
		busy = true;
		error = null;
		try {
			await onSave(flag.name, pendingValue, pendingReason.trim() || null);
			pendingReason = '';
		} catch (err) {
			error = err instanceof Error ? err.message : 'Save failed';
		} finally {
			busy = false;
		}
	}

	async function reset() {
		busy = true;
		error = null;
		try {
			await onReset(flag.name, pendingReason.trim() || null);
			pendingReason = '';
		} catch (err) {
			error = err instanceof Error ? err.message : 'Reset failed';
		} finally {
			busy = false;
		}
	}

	function formatDefault(value: FeatureFlagValue): string {
		if (value === null || value === undefined) return '(empty)';
		if (typeof value === 'boolean') return value ? 'true' : 'false';
		return value;
	}

	function formatUpdated(): string {
		if (!flag.updatedAtUtc) return '';
		const d = new Date(flag.updatedAtUtc);
		const who = flag.updatedByUserName ?? 'unknown';
		return `Last changed ${d.toLocaleString()} by ${who}`;
	}
</script>

<Card class="hover:shadow-md transition-shadow">
	<CardContent class="pt-6">
		<div class="flex items-start justify-between gap-6">
			<div class="flex-1 min-w-0">
				<div class="flex items-center gap-2 mb-2 flex-wrap">
					<h3 class="font-semibold text-lg break-all">{flag.name}</h3>

					{#if hasPendingChange}
						<Badge variant="outline" class="bg-amber-50 border-amber-200 text-amber-700">
							<AlertCircle class="w-3 h-3 mr-1" />
							Modified
						</Badge>
					{:else if isBool && flag.currentValue === true}
						<Badge variant="default" class="bg-green-50 border-green-200 text-green-700">
							<CheckCircle class="w-3 h-3 mr-1" />
							Enabled
						</Badge>
					{:else if isBool && flag.currentValue === false}
						<Badge variant="outline" class="bg-gray-50 border-gray-200 text-gray-600">
							Disabled
						</Badge>
					{/if}

					{#if flag.isOverridden}
						<Badge variant="outline" class="bg-blue-50 border-blue-200 text-blue-700">
							Overridden
						</Badge>
					{/if}

					{#if parentDisabled && flag.currentValue}
						<Badge variant="outline" class="bg-red-50 border-red-200 text-red-700">
							Parent disabled
						</Badge>
					{/if}
				</div>

				<p class="text-sm text-muted-foreground mb-2">{flag.description}</p>

				<div class="text-xs text-muted-foreground space-y-0.5">
					<div>
						Default: <span class="font-mono">{formatDefault(flag.defaultValue)}</span>
					</div>
					{#if flag.requiresFlag}
						<div>
							Requires: <span class="font-mono">{flag.requiresFlag}</span>
						</div>
					{/if}
					{#if flag.updatedAtUtc}
						<div>{formatUpdated()}</div>
					{/if}
				</div>
			</div>

			<div class="flex flex-col items-end gap-3 min-w-[180px]">
				{#if isBool}
					<Switch
						checked={pendingValue === true}
						onCheckedChange={(c: boolean) => (pendingValue = c)}
						disabled={busy}
					/>
				{:else if isString}
					{#if flag.name === 'AlertSystemUserAllowlist'}
						<Textarea
							value={(pendingValue as string | null) ?? ''}
							oninput={(e) =>
								(pendingValue = (e.target as HTMLTextAreaElement).value || null)}
							placeholder="e.g. 1, 2, 3"
							class="font-mono text-sm min-w-[240px]"
							rows={3}
							disabled={busy}
						/>
					{:else}
						<Input
							value={(pendingValue as string | null) ?? ''}
							oninput={(e) =>
								(pendingValue = (e.target as HTMLInputElement).value || null)}
							placeholder="(empty)"
							class="font-mono text-sm min-w-[240px]"
							disabled={busy}
						/>
					{/if}
				{/if}

				<div class="flex gap-2">
					<Button
						variant="ghost"
						size="sm"
						onclick={() => onShowHistory(flag.name)}
						disabled={busy}
					>
						<History class="w-4 h-4 mr-1" />
						History
					</Button>
					<Button
						variant="ghost"
						size="sm"
						onclick={reset}
						disabled={busy || !flag.isOverridden}
					>
						<RotateCcw class="w-4 h-4 mr-1" />
						Reset
					</Button>
				</div>
			</div>
		</div>

		{#if hasPendingChange}
			<div class="mt-4 pt-4 border-t flex items-end gap-3">
				<div class="flex-1">
					<label
						for="reason-{flag.name}"
						class="block text-xs font-medium text-muted-foreground mb-1"
					>
						Reason (optional but recommended for sensitive flags)
					</label>
					<Input
						id="reason-{flag.name}"
						value={pendingReason}
						oninput={(e) => (pendingReason = (e.target as HTMLInputElement).value)}
						placeholder="Why are you changing this?"
						disabled={busy}
					/>
				</div>
				<Button onclick={save} disabled={busy}>
					{busy ? 'Saving…' : 'Save'}
				</Button>
				<Button
					variant="outline"
					onclick={() => {
						pendingValue = flag.currentValue;
						pendingReason = '';
						error = null;
					}}
					disabled={busy}
				>
					Cancel
				</Button>
			</div>
		{/if}

		{#if error}
			<div class="mt-3 text-sm text-red-600 flex items-center gap-1">
				<AlertCircle class="w-4 h-4" />
				{error}
			</div>
		{/if}
	</CardContent>
</Card>
