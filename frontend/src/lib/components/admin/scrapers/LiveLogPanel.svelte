<script lang="ts">
	import { onMount, onDestroy } from 'svelte';
	import { WindowEvents } from '$lib/constants/signalr';
	import type { ScrapingLogEntry } from '$lib/types/signalr';
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import { Button } from '$lib/components/ui/button';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Terminal, ArrowDownToLine, Pause, Play, Trash2 } from '@lucide/svelte';

	interface Props {
		scraperId: number;
		runId?: number | string | null;
		maxEntries?: number;
		title?: string;
	}

	let { scraperId, runId = null, maxEntries = 2000, title = 'Live Logs' }: Props = $props();

	interface LogLine {
		id: number;
		level: ScrapingLogEntry['level'];
		message: string;
		timestamp: string;
		module?: string;
	}

	let entries = $state<LogLine[]>([]);
	let nextId = 0;
	let autoScroll = $state(true);
	let paused = $state(false);
	let pendingCount = $state(0);
	let levelFilter = $state<'all' | 'debug' | 'info' | 'warning' | 'error'>('all');

	// Virtualization params
	const ROW_HEIGHT = 20; // px per line
	const OVERSCAN = 10;
	let viewport = $state<HTMLDivElement | null>(null);
	let scrollTop = $state(0);
	let viewportHeight = $state(400);

	let filteredEntries = $derived.by(() => {
		if (levelFilter === 'all') return entries;
		const target = levelFilter.toUpperCase();
		return entries.filter((e) => {
			const lvl = (e.level ?? '').toUpperCase();
			if (target === 'ERROR') return lvl === 'ERROR' || lvl === 'CRITICAL';
			if (target === 'WARNING') return lvl === 'WARNING' || lvl === 'WARN';
			return lvl === target;
		});
	});

	let totalHeight = $derived(filteredEntries.length * ROW_HEIGHT);
	let startIndex = $derived(Math.max(0, Math.floor(scrollTop / ROW_HEIGHT) - OVERSCAN));
	let visibleCount = $derived(Math.ceil(viewportHeight / ROW_HEIGHT) + OVERSCAN * 2);
	let endIndex = $derived(Math.min(filteredEntries.length, startIndex + visibleCount));
	let visibleSlice = $derived(filteredEntries.slice(startIndex, endIndex));
	let topPad = $derived(startIndex * ROW_HEIGHT);

	const BOTTOM_THRESHOLD = 24; // px

	function isAtBottom(): boolean {
		if (!viewport) return true;
		const dist = viewport.scrollHeight - viewport.scrollTop - viewport.clientHeight;
		return dist <= BOTTOM_THRESHOLD;
	}

	function onScroll() {
		if (!viewport) return;
		scrollTop = viewport.scrollTop;
		const atBottom = isAtBottom();
		// Toggle auto-scroll based on user position
		if (atBottom && !autoScroll) {
			autoScroll = true;
			pendingCount = 0;
		} else if (!atBottom && autoScroll) {
			autoScroll = false;
		}
	}

	function scrollToBottom() {
		if (!viewport) return;
		viewport.scrollTop = viewport.scrollHeight;
		autoScroll = true;
		pendingCount = 0;
	}

	function appendLog(entry: ScrapingLogEntry) {
		if (paused) return;
		entries.push({
			id: nextId++,
			level: entry.level,
			message: entry.message,
			timestamp: entry.timestamp,
			module: entry.module
		});
		// Cap buffer
		if (entries.length > maxEntries) {
			entries.splice(0, entries.length - maxEntries);
		}
		if (autoScroll) {
			// Defer to allow DOM update
			queueMicrotask(() => {
				if (viewport && autoScroll) {
					viewport.scrollTop = viewport.scrollHeight;
				}
			});
		} else {
			pendingCount++;
		}
	}

	function clearLogs() {
		entries = [];
		pendingCount = 0;
	}

	function togglePause() {
		paused = !paused;
	}

	const handleScraperLog = (event: Event) => {
		const ce = event as CustomEvent<{ scraperId: string | number; logEntry: ScrapingLogEntry }>;
		const detail = ce.detail;
		if (!detail || !detail.logEntry) return;
		// Filter to this scraper. The hub broadcasts per scraper; runId is also
		// honored implicitly because the page joins/leaves the run group.
		const sid = typeof detail.scraperId === 'string' ? parseInt(detail.scraperId, 10) : detail.scraperId;
		if (sid !== scraperId) return;
		void runId; // runId is handled at the page level via joinRunGroup/leaveRunGroup
		appendLog(detail.logEntry);
	};

	let resizeObserver: ResizeObserver | null = null;

	onMount(() => {
		window.addEventListener(WindowEvents.scraperLog, handleScraperLog);

		if (viewport) {
			viewportHeight = viewport.clientHeight;
			resizeObserver = new ResizeObserver(() => {
				if (viewport) viewportHeight = viewport.clientHeight;
			});
			resizeObserver.observe(viewport);
		}
	});

	onDestroy(() => {
		window.removeEventListener(WindowEvents.scraperLog, handleScraperLog);
		if (resizeObserver) {
			resizeObserver.disconnect();
			resizeObserver = null;
		}
	});

	function levelClass(level: ScrapingLogEntry['level']): string {
		switch (level) {
			case 'CRITICAL':
			case 'ERROR':
				return 'text-red-400';
			case 'WARNING':
				return 'text-yellow-400';
			case 'INFO':
				return 'text-sky-300';
			case 'DEBUG':
				return 'text-muted-foreground';
			default:
				return '';
		}
	}

	function formatTs(ts: string): string {
		try {
			const d = new Date(ts);
			if (isNaN(d.getTime())) return ts;
			return d.toLocaleTimeString();
		} catch {
			return ts;
		}
	}
</script>

<Card>
	<CardHeader class="flex flex-row items-center justify-between space-y-0 pb-3">
		<CardTitle class="flex items-center space-x-2 text-base">
			<Terminal class="h-4 w-4" />
			<span>{title}</span>
			<Badge variant="secondary" class="ml-2">{entries.length}</Badge>
			{#if runId != null}
				<Badge variant="outline" class="ml-1">run {runId}</Badge>
			{/if}
		</CardTitle>
		<div class="flex items-center space-x-2">
			<select
				bind:value={levelFilter}
				aria-label="Filter logs by level"
				class="h-8 rounded-md border border-input bg-background px-2 text-xs"
			>
				<option value="all">All Levels</option>
				<option value="debug">Debug</option>
				<option value="info">Info</option>
				<option value="warning">Warning</option>
				<option value="error">Error</option>
			</select>
			{#if !autoScroll && pendingCount > 0}
				<Button variant="default" size="sm" onclick={scrollToBottom} aria-label="Resume auto-scroll">
					<ArrowDownToLine class="h-3.5 w-3.5 mr-1" />
					{pendingCount} new
				</Button>
			{:else if !autoScroll}
				<Button variant="outline" size="sm" onclick={scrollToBottom} aria-label="Scroll to bottom">
					<ArrowDownToLine class="h-3.5 w-3.5" />
				</Button>
			{/if}
			<Button variant="outline" size="sm" onclick={togglePause} aria-label={paused ? 'Resume log capture' : 'Pause log capture'}>
				{#if paused}
					<Play class="h-3.5 w-3.5 mr-1" /> Resume
				{:else}
					<Pause class="h-3.5 w-3.5 mr-1" /> Pause
				{/if}
			</Button>
			<Button variant="outline" size="sm" onclick={clearLogs} aria-label="Clear log buffer">
				<Trash2 class="h-3.5 w-3.5" />
			</Button>
		</div>
	</CardHeader>
	<CardContent>
		<div
			bind:this={viewport}
			onscroll={onScroll}
			role="log"
			aria-live={autoScroll ? 'polite' : 'off'}
			aria-relevant="additions"
			aria-label="Scraper live log output"
			class="relative h-96 overflow-auto rounded-md border bg-zinc-950 font-mono text-xs text-zinc-100"
		>
			{#if entries.length === 0}
				<div class="flex h-full items-center justify-center text-muted-foreground">
					Waiting for log output…
				</div>
			{:else}
				<div style="height: {totalHeight}px; position: relative;">
					<div style="position: absolute; top: {topPad}px; left: 0; right: 0;">
						{#each visibleSlice as line (line.id)}
							<div
								class="flex items-start gap-2 px-3 leading-5 whitespace-pre-wrap"
								style="height: {ROW_HEIGHT}px; line-height: {ROW_HEIGHT}px;"
							>
								<span class="shrink-0 text-zinc-500">{formatTs(line.timestamp)}</span>
								<span class="shrink-0 w-16 font-semibold {levelClass(line.level)}">{line.level}</span>
								{#if line.module}
									<span class="shrink-0 text-zinc-400">{line.module}</span>
								{/if}
								<span class="truncate">{line.message}</span>
							</div>
						{/each}
					</div>
				</div>
			{/if}
		</div>
		<p class="mt-2 text-xs text-muted-foreground">
			{#if paused}
				Capture paused — incoming log lines are dropped.
			{:else if autoScroll}
				Auto-scroll active. Scroll up to pause.
			{:else}
				Auto-scroll paused (scrolled up). Click "scroll to bottom" to resume.
			{/if}
		</p>
	</CardContent>
</Card>
