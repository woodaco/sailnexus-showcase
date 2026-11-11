<script lang="ts">
	import { Dialog, DialogContent, DialogHeader, DialogTitle } from '$lib/components/ui/dialog';
	import { Button } from '$lib/components/ui/button';
	import { FileText, Loader2, Copy } from '@lucide/svelte';
	import type { SubprocessOutput } from '$lib/types/fixturePipeline';

	interface Props {
		open: boolean;
		loading: boolean;
		subprocessOutput: SubprocessOutput | null;
		onCopy: (text: string) => void;
	}
	let { open = $bindable(), loading, subprocessOutput, onCopy }: Props = $props();
</script>

<Dialog bind:open>
	<DialogContent class="max-w-3xl max-h-[80vh]">
		<DialogHeader>
			<DialogTitle class="flex items-center gap-2">
				<FileText class="h-5 w-5" />
				Subprocess Output
			</DialogTitle>
		</DialogHeader>
		{#if loading}
			<div class="flex items-center justify-center py-8">
				<Loader2 class="h-6 w-6 animate-spin" />
			</div>
		{:else if subprocessOutput}
			<div class="space-y-4 overflow-y-auto max-h-[60vh]">
				{#if subprocessOutput.stdout}
					<div>
						<div class="flex items-center justify-between mb-1">
							<span class="text-sm font-medium">stdout</span>
							<Button variant="ghost" size="sm" onclick={() => onCopy(subprocessOutput?.stdout ?? '')}>
								<Copy class="h-3 w-3 mr-1" />
								Copy
							</Button>
						</div>
						<pre class="text-xs bg-muted/50 p-3 rounded-lg overflow-x-auto whitespace-pre-wrap break-all font-mono max-h-64 overflow-y-auto">{subprocessOutput.stdout}</pre>
					</div>
				{/if}
				{#if subprocessOutput.stderr}
					<div>
						<div class="flex items-center justify-between mb-1">
							<span class="text-sm font-medium text-red-400">stderr</span>
							<Button variant="ghost" size="sm" onclick={() => onCopy(subprocessOutput?.stderr ?? '')}>
								<Copy class="h-3 w-3 mr-1" />
								Copy
							</Button>
						</div>
						<pre class="text-xs bg-red-500/10 p-3 rounded-lg overflow-x-auto whitespace-pre-wrap break-all font-mono max-h-64 overflow-y-auto border border-red-500/20">{subprocessOutput.stderr}</pre>
					</div>
				{/if}
				{#if !subprocessOutput.stdout && !subprocessOutput.stderr}
					<p class="text-sm text-muted-foreground text-center py-4">No subprocess output available</p>
				{/if}
			</div>
		{/if}
	</DialogContent>
</Dialog>
