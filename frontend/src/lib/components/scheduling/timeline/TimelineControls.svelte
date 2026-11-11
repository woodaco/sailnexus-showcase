<script lang="ts">
	import { Button } from '$lib/components/ui/button';
	import { Card, CardContent } from '$lib/components/ui/card';
	import { Badge } from '$lib/components/ui/badge';
	import * as Select from '$lib/components/ui/select';
	import { ChevronLeft, ChevronRight, ZoomIn, ZoomOut, RotateCcw } from '@lucide/svelte';
	import { format } from 'date-fns';

	type ViewMode = 'hour' | 'day' | 'week' | 'month';

	interface Props {
		currentDate: Date;
		viewMode: ViewMode;
		zoomLevel: number;
		jobCount: number;
		conflictCount: number;
		onNavigate: (direction: 'prev' | 'next') => void;
		onGoToToday: () => void;
		onViewModeChange: (mode: ViewMode) => void;
		onZoomIn: () => void;
		onZoomOut: () => void;
		onResetZoom: () => void;
	}

	let {
		currentDate,
		viewMode,
		zoomLevel,
		jobCount,
		conflictCount,
		onNavigate,
		onGoToToday,
		onViewModeChange,
		onZoomIn,
		onZoomOut,
		onResetZoom
	}: Props = $props();
</script>

<Card class="bg-gradient-to-r from-slate-800 to-slate-700 border border-purple-500/30">
	<CardContent class="p-4">
		<div class="flex items-center justify-between">
			<!-- Navigation Controls -->
			<div class="flex items-center space-x-4">
				<div class="flex items-center space-x-2">
					<Button size="sm" variant="outline" onclick={() => onNavigate('prev')} class="border-cyan-400/30">
						<ChevronLeft class="w-4 h-4" />
					</Button>
					<Button size="sm" variant="outline" onclick={onGoToToday} class="border-purple-400/30">
						Today
					</Button>
					<Button size="sm" variant="outline" onclick={() => onNavigate('next')} class="border-cyan-400/30">
						<ChevronRight class="w-4 h-4" />
					</Button>
				</div>

				<div class="text-lg font-bold text-transparent bg-gradient-to-r from-purple-300 to-cyan-300 bg-clip-text">
					{format(currentDate, 'MMMM yyyy')}
				</div>
			</div>

			<!-- View Mode Controls -->
			<div class="flex items-center space-x-4">
				<!-- Zoom Controls -->
				<div class="flex items-center space-x-1 border-r border-gray-200 dark:border-slate-600 pr-4">
					<Button size="sm" variant="ghost" onclick={onZoomOut} disabled={zoomLevel <= 0.5} class="h-8 w-8 p-0" title="Zoom out">
						<ZoomOut class="w-4 h-4" />
					</Button>
					<span class="text-xs text-cyan-300 font-mono w-12 text-center">{Math.round(zoomLevel * 100)}%</span>
					<Button size="sm" variant="ghost" onclick={onZoomIn} disabled={zoomLevel >= 3} class="h-8 w-8 p-0" title="Zoom in">
						<ZoomIn class="w-4 h-4" />
					</Button>
					<Button size="sm" variant="ghost" onclick={onResetZoom} class="h-8 w-8 p-0" title="Reset zoom">
						<RotateCcw class="w-4 h-4" />
					</Button>
				</div>

				<Select.Root type="single" value={viewMode} onValueChange={(v: string | undefined) => onViewModeChange((v as ViewMode) || 'day')}>
					<Select.Trigger class="w-32 bg-gray-100 dark:bg-slate-700 border-purple-600/30">
						<Select.Value placeholder="View mode" />
					</Select.Trigger>
					<Select.Content class="bg-white dark:bg-slate-800 border-purple-500/30">
						<Select.Item value="hour">Hour View</Select.Item>
						<Select.Item value="day">Day View</Select.Item>
						<Select.Item value="week">Week View</Select.Item>
						<Select.Item value="month">Month View</Select.Item>
					</Select.Content>
				</Select.Root>

				<div class="flex items-center space-x-2">
					<Badge variant="outline" class="bg-blue-600/20 text-blue-300">
						{jobCount} Jobs
					</Badge>
					<Badge variant="outline" class="bg-red-600/20 text-red-300">
						{conflictCount} Conflicts
					</Badge>
				</div>
			</div>
		</div>
	</CardContent>
</Card>
