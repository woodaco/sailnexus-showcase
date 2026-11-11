<script lang="ts">
	import {
		Compass, Brain, Clock, Globe, Activity,
		CheckCircle, XCircle, FileText
	} from '@lucide/svelte';
	import type { Component } from 'svelte';
	import type { IconProps } from '@lucide/svelte';
	import type { ActivityLogEntry } from './types';

	type IconComponent = Component<IconProps>;

	interface Props {
		log: ActivityLogEntry;
		isExpanded: boolean;
		onToggle: () => void;
	}

	let { log, isExpanded, onToggle }: Props = $props();

	function getPhaseColor(phase: string): string {
		switch (phase.toLowerCase()) {
			case 'discovery': return 'bg-blue-600/60 text-blue-200 border-blue-400/40';
			case 'crawling': return 'bg-cyan-600/60 text-cyan-200 border-cyan-400/40';
			case 'extraction': return 'bg-purple-600/60 text-purple-200 border-purple-400/40';
			case 'processing': return 'bg-amber-600/60 text-amber-200 border-amber-400/40';
			case 'validation': return 'bg-green-600/60 text-green-200 border-green-400/40';
			case 'complete': return 'bg-emerald-600/60 text-emerald-200 border-emerald-400/40';
			case 'error': return 'bg-red-600/60 text-red-200 border-red-400/40';
			default: return 'bg-slate-600/60 text-slate-200 border-slate-400/40';
		}
	}

	function getPhaseIcon(phase: string): IconComponent {
		switch (phase.toLowerCase()) {
			case 'discovery': return Compass;
			case 'crawling': return Globe;
			case 'extraction': return FileText;
			case 'processing': return Brain;
			case 'validation': return CheckCircle;
			case 'complete': return CheckCircle;
			case 'error': return XCircle;
			default: return Activity;
		}
	}

	function formatTimestamp(timestamp: string): string {
		return new Date(timestamp).toLocaleTimeString();
	}

	function formatDuration(ms: number): string {
		if (ms < 1000) return `${ms}ms`;
		if (ms < 60000) return `${(ms / 1000).toFixed(1)}s`;
		const mins = Math.floor(ms / 60000);
		const secs = Math.floor((ms % 60000) / 1000);
		return `${mins}m ${secs}s`;
	}

	function formatBytes(bytes: number): string {
		if (bytes === 0) return '0 B';
		if (bytes < 1024) return `${bytes} B`;
		if (bytes < 1048576) return `${(bytes / 1024).toFixed(1)} KB`;
		return `${(bytes / 1048576).toFixed(1)} MB`;
	}

	const PhaseIcon = $derived(getPhaseIcon(log.phase));
</script>

<button
	type="button"
	onclick={onToggle}
	class="w-full text-left py-2 px-3 -mx-1 rounded-lg hover:bg-slate-800/60 transition-colors cursor-pointer {isExpanded ? 'bg-slate-800/40' : ''}"
>
	<div class="flex items-center gap-3 flex-wrap">
		<div class="flex items-center gap-1 shrink-0">
			<Clock class="w-3 h-3 text-purple-400" />
			<span class="text-purple-300 text-xs w-[4.5rem]">
				{formatTimestamp(log.timestamp)}
			</span>
		</div>

		<span class="inline-flex items-center gap-1 px-2 py-0.5 rounded text-xs font-bold border {getPhaseColor(log.phase)} shrink-0">
			<PhaseIcon class="w-3 h-3" />
			{log.phaseDisplayName || log.phase}
		</span>

		{#if log.subPhaseDisplayName || log.subPhase}
			<span class="text-slate-400 text-xs shrink-0">
				/ {log.subPhaseDisplayName || log.subPhase}
			</span>
		{/if}

		<div class="flex items-center gap-2 shrink-0">
			<div class="w-16 h-1.5 bg-slate-700 rounded-full overflow-hidden">
				<div
					class="h-full rounded-full transition-all duration-300 {log.progressPercentage >= 100 ? 'bg-emerald-400' : log.progressPercentage >= 50 ? 'bg-cyan-400' : 'bg-purple-400'}"
					style="width: {Math.min(log.progressPercentage, 100)}%"
				></div>
			</div>
			<span class="text-xs font-bold {log.progressPercentage >= 100 ? 'text-emerald-300' : 'text-cyan-300'} w-8 text-right">
				{Math.round(log.progressPercentage)}%
			</span>
		</div>

		{#if log.currentAction}
			<span class="text-cyan-100 text-xs truncate flex-1 min-w-0">
				{log.currentAction}
			</span>
		{/if}

		{#if log.itemsProcessed > 0 || log.itemsFound > 0}
			<span class="text-xs text-slate-400 shrink-0">
				{log.itemsProcessed}/{log.itemsFound} items
			</span>
		{/if}

		{#if log.errorsEncountered > 0}
			<span class="text-xs text-red-400 font-bold shrink-0">
				{log.errorsEncountered} err
			</span>
		{/if}
	</div>
</button>

{#if isExpanded}
	<div class="ml-6 mr-2 mb-2 p-3 bg-slate-800/60 rounded-lg border border-slate-600/40 space-y-3">
		{#if log.currentUrl}
			<div class="flex items-center gap-2 text-xs">
				<Globe class="w-3 h-3 text-cyan-400 shrink-0" />
				<span class="text-slate-400">URL:</span>
				<span class="text-cyan-200 truncate">{log.currentUrl}</span>
			</div>
		{/if}

		{#if log.currentElement}
			<div class="flex items-center gap-2 text-xs">
				<FileText class="w-3 h-3 text-purple-400 shrink-0" />
				<span class="text-slate-400">Element:</span>
				<span class="text-purple-200 font-mono">{log.currentElement}</span>
			</div>
		{/if}

		<div class="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Found</span>
				<span class="text-cyan-200 font-bold">{log.itemsFound}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Processed</span>
				<span class="text-cyan-200 font-bold">{log.itemsProcessed}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Successful</span>
				<span class="text-emerald-300 font-bold">{log.itemsSuccessful}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Failed</span>
				<span class="text-red-300 font-bold">{log.itemsFailed}</span>
			</div>
		</div>

		<div class="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Quality</span>
				<span class="text-amber-200 font-bold">{log.averageQualityScore.toFixed(2)}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Confidence</span>
				<span class="text-amber-200 font-bold">{(log.extractionConfidence * 100).toFixed(0)}%</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Elapsed</span>
				<span class="text-purple-200 font-bold">{formatDuration(log.totalElapsedMs)}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">ETA</span>
				<span class="text-purple-200 font-bold">
					{log.estimatedRemainingMs != null ? formatDuration(log.estimatedRemainingMs) : '--'}
				</span>
			</div>
		</div>

		<div class="grid grid-cols-2 sm:grid-cols-4 gap-3 text-xs">
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Pages</span>
				<span class="text-cyan-200 font-bold">{log.pagesLoaded}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Downloaded</span>
				<span class="text-cyan-200 font-bold">{formatBytes(log.bytesDownloaded)}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Requests</span>
				<span class="text-cyan-200 font-bold">{log.requestsMade}</span>
			</div>
			<div class="bg-slate-900/50 rounded p-2">
				<span class="text-slate-500 block">Errors</span>
				<span class="{log.errorsEncountered > 0 ? 'text-red-300' : 'text-emerald-300'} font-bold">{log.errorsEncountered}</span>
			</div>
		</div>
	</div>
{/if}

