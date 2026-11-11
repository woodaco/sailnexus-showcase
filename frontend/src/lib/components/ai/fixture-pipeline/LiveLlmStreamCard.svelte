<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle, CardDescription } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Activity } from '@lucide/svelte';
	import type { PipelineStatusResponse } from '$lib/types/fixturePipeline';

	interface Props {
		stream: PipelineStatusResponse['pipeline'];
	}
	let { stream }: Props = $props();
</script>

<Card>
	<CardHeader class="pb-3">
		<CardTitle class="flex items-center gap-2 text-sm font-medium">
			<Activity class="h-4 w-4 text-blue-500 animate-pulse" />
			Live LLM Stream
		</CardTitle>
		{#if stream.current_fixture}
			<CardDescription class="text-xs truncate">
				{stream.current_fixture}
			</CardDescription>
		{/if}
	</CardHeader>
	<CardContent class="space-y-3">
		<div class="flex items-center gap-3 flex-wrap">
			<Badge variant={stream.stream_phase === 'thinking' ? 'secondary' : stream.stream_phase === 'output' ? 'default' : 'outline'}>
				{stream.stream_phase === 'thinking' ? 'Thinking' :
				 stream.stream_phase === 'output' ? 'Generating JSON' :
				 stream.stream_phase === 'complete' ? 'Complete' : 'Waiting'}
			</Badge>
			{#if stream.stream_speed}
				<span class="text-xs text-muted-foreground">{stream.stream_speed} tok/s</span>
			{/if}
			{#if stream.stream_elapsed}
				<span class="text-xs text-muted-foreground">{stream.stream_elapsed}s elapsed</span>
			{/if}
		</div>
		<div class="grid grid-cols-2 gap-3">
			<div class="rounded-md bg-muted/50 p-2">
				<div class="text-xs text-muted-foreground">Thinking</div>
				<div class="text-lg font-semibold">~{(stream.stream_thinking_tokens ?? 0).toLocaleString()}</div>
			</div>
			<div class="rounded-md bg-muted/50 p-2">
				<div class="text-xs text-muted-foreground">Output</div>
				<div class="text-lg font-semibold">~{(stream.stream_output_tokens ?? 0).toLocaleString()}</div>
			</div>
		</div>
		<div class="text-xs text-muted-foreground">
			{stream.listings_extracted} listings | {stream.models_extracted} models extracted
		</div>
	</CardContent>
</Card>
