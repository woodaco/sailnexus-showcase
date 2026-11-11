<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Dialog, DialogContent, DialogHeader, DialogTitle, DialogFooter, DialogDescription } from '$lib/components/ui/dialog';
	import { RefreshCw, CheckCircle, XCircle, Copy, AlertTriangle, MessageSquare } from '@lucide/svelte';
	import type { LlmRequestLogDto } from '$lib/types/llmRequestLog';
	import { formatTimestamp, formatDuration, formatNumber, truncateUrl } from './logFormatters';
	import { notifications } from '$lib/stores/toastStore.svelte';

	interface Props {
		open: boolean;
		loadingDetails: boolean;
		details: LlmRequestLogDto | null;
		onOpenChange: (open: boolean) => void;
	}

	let { open = $bindable(), loadingDetails, details, onOpenChange }: Props = $props();

	function copyToClipboard(text: string) {
		navigator.clipboard
			.writeText(text)
			.then(() => {
				notifications.add({ title: 'Copied', message: 'Text copied to clipboard', type: 'success' });
			})
			.catch(() => {
				notifications.add({ title: 'Error', message: 'Failed to copy to clipboard', type: 'error' });
			});
	}
</script>

<Dialog bind:open {onOpenChange}>
	<DialogContent class="max-h-[90vh] flex flex-col p-0 gap-0 overflow-hidden">
		<DialogHeader class="px-6 py-4 border-b border-cyan-400/20 shrink-0 bg-gradient-to-r from-slate-800/60 to-slate-700/60" style="min-width: 0;">
			<DialogTitle class="flex items-center gap-2 text-cyan-100">
				<MessageSquare class="h-5 w-5 text-cyan-400" />
				<span>Request Log Details</span>
			</DialogTitle>
			{#if details}
				<DialogDescription class="text-cyan-300/70 flex flex-wrap items-center gap-x-2 gap-y-1" style="word-break: break-word;">
					<span class="font-mono text-purple-300">{details.model}</span>
					<span class="text-cyan-500/60">·</span>
					<span class="text-amber-300">{details.operationType}</span>
					<span class="text-cyan-500/60">·</span>
					<span class="font-mono text-xs">{formatTimestamp(details.requestTimestamp)}</span>
				</DialogDescription>
			{/if}
		</DialogHeader>

		{#if loadingDetails}
			<div class="flex-1 flex items-center justify-center py-16">
				<RefreshCw class="h-8 w-8 animate-spin text-cyan-400" />
				<span class="ml-3 font-mono text-cyan-300/70">Loading details...</span>
			</div>
		{:else if details}
			<div class="grid grid-cols-2 md:grid-cols-4 gap-0 border-b border-cyan-400/20 bg-slate-900/40 shrink-0" style="min-width: 0;">
				<div class="px-5 py-3 border-r border-cyan-400/10" style="min-width: 0;">
					<p class="text-[10px] uppercase tracking-wider text-cyan-400/60 mb-0.5">Duration</p>
					<p class="text-base font-mono font-semibold text-orange-300">{formatDuration(details.totalDurationMs)}</p>
				</div>
				<div class="px-5 py-3 md:border-r border-cyan-400/10" style="min-width: 0;">
					<p class="text-[10px] uppercase tracking-wider text-cyan-400/60 mb-0.5">Tokens</p>
					<p class="text-base font-mono font-semibold text-indigo-300">
						<span class="text-indigo-400/60 text-sm">{formatNumber(details.promptTokens)}</span>
						<span class="text-indigo-500/40 mx-1">→</span>
						<span>{formatNumber(details.completionTokens)}</span>
					</p>
				</div>
				<div class="px-5 py-3 border-r border-cyan-400/10" style="min-width: 0;">
					<p class="text-[10px] uppercase tracking-wider text-cyan-400/60 mb-0.5">Server</p>
					<p class="text-sm font-medium text-emerald-300 truncate" title={details.serverName || 'Unknown'}>{details.serverName || 'Unknown'}</p>
					<p class="text-[11px] text-emerald-400/50 font-mono truncate" title={details.serverUrl}>{truncateUrl(details.serverUrl)}</p>
				</div>
				<div class="px-5 py-3" style="min-width: 0;">
					<p class="text-[10px] uppercase tracking-wider text-cyan-400/60 mb-0.5">Status</p>
					<div>
						{#if details.success}
							<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-emerald-500/20 text-emerald-300 border border-emerald-400/30">
								<CheckCircle class="h-3 w-3 mr-1 shrink-0" />
								Success
							</span>
						{:else}
							<span class="inline-flex items-center px-2 py-0.5 rounded-full text-xs font-medium bg-red-500/20 text-red-300 border border-red-400/30" style="word-break: break-all;">
								<XCircle class="h-3 w-3 mr-1 shrink-0" />
								{details.errorCode || 'Error'}
							</span>
						{/if}
					</div>
				</div>
			</div>

			<div class="flex-1 overflow-y-auto px-6 py-5 space-y-5" style="min-width: 0;">
				<section style="min-width: 0;">
					<h3 class="text-[10px] uppercase tracking-wider text-cyan-400/70 mb-2 font-semibold">Timing Breakdown</h3>
					<div class="grid grid-cols-2 md:grid-cols-4 gap-3" style="min-width: 0;">
						<div class="p-3 bg-slate-800/40 rounded-lg border border-cyan-400/15">
							<p class="text-[11px] text-cyan-400/60 mb-1">Queue Wait</p>
							<p class="text-sm font-mono font-medium text-cyan-200">{formatDuration(details.queueWaitMs)}</p>
						</div>
						<div class="p-3 bg-slate-800/40 rounded-lg border border-purple-400/15">
							<p class="text-[11px] text-purple-400/60 mb-1">Generation Time</p>
							<p class="text-sm font-mono font-medium text-purple-200">{formatDuration(details.generationMs)}</p>
						</div>
						<div class="p-3 bg-slate-800/40 rounded-lg border border-emerald-400/15">
							<p class="text-[11px] text-emerald-400/60 mb-1">Total Duration</p>
							<p class="text-sm font-mono font-medium text-emerald-200">{formatDuration(details.totalDurationMs)}</p>
						</div>
						<div class="p-3 bg-slate-800/40 rounded-lg border border-amber-400/15">
							<p class="text-[11px] text-amber-400/60 mb-1">Retry Attempt</p>
							<p class="text-sm font-mono font-medium text-amber-200">{details.retryAttempt}</p>
						</div>
					</div>
				</section>

				{#if details.temperature !== undefined || details.maxTokens !== undefined || details.topK !== undefined || details.topP !== undefined || details.contextWindowSize !== undefined}
					<section style="min-width: 0;">
						<h3 class="text-[10px] uppercase tracking-wider text-cyan-400/70 mb-2 font-semibold">Parameters</h3>
						<div class="flex flex-wrap gap-2">
							{#if details.temperature !== undefined}
								<span class="px-2.5 py-1 bg-indigo-500/10 text-indigo-200 text-xs rounded-md border border-indigo-400/20 font-mono">Temp: {details.temperature}</span>
							{/if}
							{#if details.topK !== undefined}
								<span class="px-2.5 py-1 bg-indigo-500/10 text-indigo-200 text-xs rounded-md border border-indigo-400/20 font-mono">Top K: {details.topK}</span>
							{/if}
							{#if details.topP !== undefined}
								<span class="px-2.5 py-1 bg-indigo-500/10 text-indigo-200 text-xs rounded-md border border-indigo-400/20 font-mono">Top P: {details.topP}</span>
							{/if}
							{#if details.maxTokens !== undefined}
								<span class="px-2.5 py-1 bg-indigo-500/10 text-indigo-200 text-xs rounded-md border border-indigo-400/20 font-mono">Max Tokens: {formatNumber(details.maxTokens)}</span>
							{/if}
							{#if details.contextWindowSize !== undefined}
								<span class="px-2.5 py-1 bg-indigo-500/10 text-indigo-200 text-xs rounded-md border border-indigo-400/20 font-mono">Context: {formatNumber(details.contextWindowSize)}</span>
							{/if}
						</div>
					</section>
				{/if}

				{#if details.errorMessage}
					<section class="p-4 bg-red-500/10 border border-red-400/30 rounded-lg" style="min-width: 0;">
						<div class="flex items-center gap-2 mb-2">
							<AlertTriangle class="h-4 w-4 text-red-400 shrink-0" />
							<h3 class="text-sm font-semibold text-red-300">Error Message</h3>
							{#if details.errorCode}
								<span class="ml-auto px-2 py-0.5 bg-red-500/20 text-red-200 text-xs rounded border border-red-400/30 font-mono" style="word-break: break-all;">{details.errorCode}</span>
							{/if}
						</div>
						<p class="text-sm text-red-200/90 font-mono leading-relaxed" style="white-space: pre-wrap; word-break: break-all; overflow-wrap: anywhere; min-width: 0;">{details.errorMessage}</p>
					</section>
				{/if}

				<div class="grid grid-cols-1 xl:grid-cols-2 gap-4" style="min-width: 0;">
					<section class="flex flex-col min-h-0" style="min-width: 0;">
						<div class="flex items-center justify-between mb-2">
							<h3 class="text-[10px] uppercase tracking-wider text-cyan-400/70 font-semibold flex items-center gap-2">
								<span>Prompt</span>
								<span class="text-cyan-500/40 normal-case tracking-normal">{formatNumber(details.promptTokens)} tokens</span>
							</h3>
							<Button
								variant="ghost"
								size="sm"
								class="h-7 px-2 text-cyan-400 hover:text-cyan-200 hover:bg-cyan-500/10"
								onclick={() => copyToClipboard(details!.fullPrompt || details!.promptPreview || '')}
							>
								<Copy class="h-3 w-3 mr-1" />
								<span class="text-xs">Copy</span>
							</Button>
						</div>
						<pre class="text-[13px] leading-relaxed font-mono bg-slate-900/60 text-cyan-100/90 p-3 rounded-md border border-cyan-400/15 flex-1" style="white-space: pre-wrap; word-break: break-all; overflow-wrap: anywhere; max-width: 100%; min-width: 0; overflow-x: hidden; overflow-y: auto; max-height: 50vh; box-sizing: border-box;">{details.fullPrompt || details.promptPreview || 'No prompt available'}</pre>
					</section>

					<section class="flex flex-col min-h-0" style="min-width: 0;">
						<div class="flex items-center justify-between mb-2">
							<h3 class="text-[10px] uppercase tracking-wider text-emerald-400/70 font-semibold flex items-center gap-2">
								<span>Response</span>
								<span class="text-emerald-500/40 normal-case tracking-normal">{formatNumber(details.completionTokens)} tokens</span>
							</h3>
							<Button
								variant="ghost"
								size="sm"
								class="h-7 px-2 text-emerald-400 hover:text-emerald-200 hover:bg-emerald-500/10"
								onclick={() => copyToClipboard(details!.fullResponse || details!.responsePreview || '')}
							>
								<Copy class="h-3 w-3 mr-1" />
								<span class="text-xs">Copy</span>
							</Button>
						</div>
						<pre class="text-[13px] leading-relaxed font-mono bg-slate-900/60 text-emerald-100/90 p-3 rounded-md border border-emerald-400/15 flex-1" style="white-space: pre-wrap; word-break: break-all; overflow-wrap: anywhere; max-width: 100%; min-width: 0; overflow-x: hidden; overflow-y: auto; max-height: 50vh; box-sizing: border-box;">{details.fullResponse || details.responsePreview || 'No response available'}</pre>
					</section>
				</div>

				<section style="min-width: 0;">
					<h3 class="text-[10px] uppercase tracking-wider text-cyan-400/70 mb-2 font-semibold">Request ID</h3>
					<div class="flex items-center gap-2 flex-wrap" style="min-width: 0;">
						<code class="bg-slate-800/60 px-2.5 py-1 rounded font-mono text-xs text-cyan-200 border border-cyan-400/15 flex-1" style="word-break: break-all; overflow-wrap: anywhere; min-width: 0;">{details.requestId}</code>
						<Button
							variant="ghost"
							size="sm"
							class="h-7 px-2 shrink-0 text-cyan-400 hover:text-cyan-200 hover:bg-cyan-500/10"
							onclick={() => copyToClipboard(details!.requestId)}
						>
							<Copy class="h-3 w-3" />
						</Button>
					</div>
				</section>
			</div>
		{:else}
			<div class="flex-1 flex items-center justify-center py-16">
				<p class="text-center text-muted-foreground">Failed to load details</p>
			</div>
		{/if}

		<DialogFooter class="px-6 py-3 border-t border-cyan-400/20 shrink-0 bg-slate-900/40">
			<Button variant="outline" onclick={() => onOpenChange(false)}>Close</Button>
		</DialogFooter>
	</DialogContent>
</Dialog>
