<script lang="ts">
	import { Input } from '$lib/components/ui/input';
	import { Label } from '$lib/components/ui/label';
	import { Textarea } from '$lib/components/ui/textarea';
	import { Switch } from '$lib/components/ui/switch';
	import { Button } from '$lib/components/ui';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from '$lib/components/ui/select';
	import {
		Target, Globe, Sparkles, Database, Shield, Clock,
		CheckCircle, Activity, AlertTriangle, Calendar, ChevronDown
	} from '@lucide/svelte';

	import type { ScraperConfiguration } from '$lib/types/scraper';

	let {
		config,
		errors,
		isValidating,
		validationComplete,
		onValidateUrl,
		onInputFocus,
		onInputBlur,
		onPlayClickSound
	}: {
		config: ScraperConfiguration;
		errors: Record<string, string>;
		isValidating: boolean;
		validationComplete: boolean;
		onValidateUrl: (url: string) => void;
		onInputFocus: (fieldName: string) => void;
		onInputBlur: (fieldName: string) => void;
		onPlayClickSound: () => void;
	} = $props();

	// Cron schedule state
	let cronError = $state<string | null>(null);
	let showCronPresets = $state(false);

	// Cron preset options
	const cronPresets = [
		{ label: 'Every 15 minutes', value: '*/15 * * * *', description: 'Runs 4 times per hour' },
		{ label: 'Every 30 minutes', value: '*/30 * * * *', description: 'Runs twice per hour' },
		{ label: 'Hourly', value: '0 * * * *', description: 'Runs at the start of every hour' },
		{ label: 'Every 2 hours', value: '0 */2 * * *', description: 'Runs every 2 hours on the hour' },
		{ label: 'Every 6 hours', value: '0 */6 * * *', description: 'Runs 4 times per day' },
		{ label: 'Daily at midnight', value: '0 0 * * *', description: 'Runs once daily at 00:00' },
		{ label: 'Daily at 2 AM', value: '0 2 * * *', description: 'Runs once daily at 02:00' },
		{ label: 'Weekly (Sunday)', value: '0 0 * * 0', description: 'Runs every Sunday at midnight' },
		{ label: 'Weekly (Monday)', value: '0 0 * * 1', description: 'Runs every Monday at midnight' },
		{ label: 'Monthly', value: '0 0 1 * *', description: 'Runs on the 1st of each month' }
	];

	function validateCronExpression(cron: string): { isValid: boolean; error: string | null } {
		if (!cron || cron.trim() === '') {
			return { isValid: true, error: null };
		}

		const parts = cron.trim().split(/\s+/);
		if (parts.length !== 5) {
			return { isValid: false, error: 'Cron expression must have exactly 5 fields (minute hour day month weekday)' };
		}

		const ranges = [
			{ name: 'minute', min: 0, max: 59 },
			{ name: 'hour', min: 0, max: 23 },
			{ name: 'day of month', min: 1, max: 31 },
			{ name: 'month', min: 1, max: 12 },
			{ name: 'day of week', min: 0, max: 6 }
		];

		for (let i = 0; i < parts.length; i++) {
			const part = parts[i];
			const range = ranges[i];

			if (part === '*') continue;

			if (part.includes('/')) {
				const [baseVal, stepVal] = part.split('/');
				const step = parseInt(stepVal, 10);
				if (isNaN(step) || step <= 0) {
					return { isValid: false, error: `Invalid step value in ${range.name}: ${stepVal}` };
				}
				if (baseVal !== '*') {
					const baseValidation = validateCronPart(baseVal, range);
					if (!baseValidation.isValid) {
						return baseValidation;
					}
				}
				continue;
			}

			if (part.includes('-') && !part.includes(',')) {
				const [start, end] = part.split('-').map(Number);
				if (isNaN(start) || isNaN(end)) {
					return { isValid: false, error: `Invalid range in ${range.name}: ${part}` };
				}
				if (start < range.min || end > range.max) {
					return { isValid: false, error: `${range.name} range ${part} is out of bounds (${range.min}-${range.max})` };
				}
				if (start > end) {
					return { isValid: false, error: `Invalid range in ${range.name}: start (${start}) is greater than end (${end})` };
				}
				continue;
			}

			if (part.includes(',')) {
				const values = part.split(',');
				for (const val of values) {
					const num = parseInt(val, 10);
					if (isNaN(num) || num < range.min || num > range.max) {
						return { isValid: false, error: `Invalid value in ${range.name} list: ${val} (must be ${range.min}-${range.max})` };
					}
				}
				continue;
			}

			const num = parseInt(part, 10);
			if (isNaN(num) || num < range.min || num > range.max) {
				return { isValid: false, error: `Invalid ${range.name}: ${part} (must be ${range.min}-${range.max})` };
			}
		}

		return { isValid: true, error: null };
	}

	function validateCronPart(part: string, range: { name: string; min: number; max: number }): { isValid: boolean; error: string | null } {
		if (part.includes('-')) {
			const [start, end] = part.split('-').map(Number);
			if (isNaN(start) || isNaN(end) || start < range.min || end > range.max || start > end) {
				return { isValid: false, error: `Invalid range in ${range.name}: ${part}` };
			}
		} else {
			const num = parseInt(part, 10);
			if (isNaN(num) || num < range.min || num > range.max) {
				return { isValid: false, error: `Invalid ${range.name}: ${part}` };
			}
		}
		return { isValid: true, error: null };
	}

	function getCronDescription(cron: string): string {
		if (!cron || cron.trim() === '') return 'No schedule configured';

		const parts = cron.trim().split(/\s+/);
		if (parts.length !== 5) return 'Invalid expression';

		const [minute, hour, dayOfMonth, month, dayOfWeek] = parts;

		if (cron === '* * * * *') return 'Every minute';
		if (cron === '*/5 * * * *') return 'Every 5 minutes';
		if (cron === '*/10 * * * *') return 'Every 10 minutes';
		if (cron === '*/15 * * * *') return 'Every 15 minutes';
		if (cron === '*/30 * * * *') return 'Every 30 minutes';
		if (cron === '0 * * * *') return 'Every hour at minute 0';
		if (cron === '0 */2 * * *') return 'Every 2 hours';
		if (cron === '0 */6 * * *') return 'Every 6 hours';
		if (cron === '0 0 * * *') return 'Daily at midnight';
		if (cron === '0 2 * * *') return 'Daily at 2:00 AM';
		if (cron === '0 0 * * 0') return 'Every Sunday at midnight';
		if (cron === '0 0 * * 1') return 'Every Monday at midnight';
		if (cron === '0 0 1 * *') return 'Monthly on the 1st at midnight';

		let description = 'Runs ';

		if (minute === '*') {
			description += 'every minute';
		} else if (minute.startsWith('*/')) {
			description += `every ${minute.slice(2)} minutes`;
		} else {
			description += `at minute ${minute}`;
		}

		if (hour !== '*') {
			if (hour.startsWith('*/')) {
				description += `, every ${hour.slice(2)} hours`;
			} else {
				description += ` of hour ${hour}`;
			}
		}

		if (dayOfMonth !== '*') {
			description += ` on day ${dayOfMonth}`;
		}

		if (month !== '*') {
			const monthNames = ['', 'Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
			if (!month.includes(',') && !month.includes('-') && !month.includes('/')) {
				description += ` of ${monthNames[parseInt(month)] || month}`;
			} else {
				description += ` in month ${month}`;
			}
		}

		if (dayOfWeek !== '*') {
			const dayNames = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
			if (!dayOfWeek.includes(',') && !dayOfWeek.includes('-') && !dayOfWeek.includes('/')) {
				description += ` on ${dayNames[parseInt(dayOfWeek)] || dayOfWeek}`;
			} else {
				description += ` on weekday ${dayOfWeek}`;
			}
		}

		return description;
	}

	function matchesCronField(value: number, expression: string, min: number, _max: number): boolean {
		if (expression === '*') return true;

		if (expression.startsWith('*/')) {
			const step = parseInt(expression.slice(2), 10);
			return (value - min) % step === 0;
		}

		if (expression.includes('-') && !expression.includes(',')) {
			const [start, end] = expression.split('-').map(Number);
			return value >= start && value <= end;
		}

		if (expression.includes(',')) {
			const values = expression.split(',').map(Number);
			return values.includes(value);
		}

		if (expression.includes('/')) {
			const [rangeStr, stepStr] = expression.split('/');
			const step = parseInt(stepStr, 10);
			if (rangeStr === '*') {
				return (value - min) % step === 0;
			}
			const max = _max;
			const [start, end] = rangeStr.includes('-') ? rangeStr.split('-').map(Number) : [parseInt(rangeStr, 10), max];
			return value >= start && value <= end && (value - start) % step === 0;
		}

		return value === parseInt(expression, 10);
	}

	function getNextRunTimes(cron: string, count: number = 3): Date[] {
		if (!cron || cron.trim() === '') return [];

		const validation = validateCronExpression(cron);
		if (!validation.isValid) return [];

		const parts = cron.trim().split(/\s+/);
		if (parts.length !== 5) return [];

		const [minuteExpr, hourExpr, dayOfMonthExpr, monthExpr, dayOfWeekExpr] = parts;
		const nextRuns: Date[] = [];
		const now = new Date();
		let current = new Date(now);
		current.setSeconds(0);
		current.setMilliseconds(0);
		current.setMinutes(current.getMinutes() + 1);

		const maxIterations = 10000;
		let iterations = 0;

		while (nextRuns.length < count && iterations < maxIterations) {
			iterations++;

			const minute = current.getMinutes();
			const hour = current.getHours();
			const dayOfMonth = current.getDate();
			const month = current.getMonth() + 1;
			const dayOfWeek = current.getDay();

			const matchesMinute = matchesCronField(minute, minuteExpr, 0, 59);
			const matchesHour = matchesCronField(hour, hourExpr, 0, 23);
			const matchesDayOfMonth = matchesCronField(dayOfMonth, dayOfMonthExpr, 1, 31);
			const matchesMonth = matchesCronField(month, monthExpr, 1, 12);
			const matchesDayOfWeek = matchesCronField(dayOfWeek, dayOfWeekExpr, 0, 6);

			if (matchesMinute && matchesHour && matchesDayOfMonth && matchesMonth && matchesDayOfWeek) {
				nextRuns.push(new Date(current));
			}

			current.setMinutes(current.getMinutes() + 1);
		}

		return nextRuns;
	}

	function formatNextRunTime(date: Date): string {
		const now = new Date();
		const diffMs = date.getTime() - now.getTime();
		const diffMins = Math.floor(diffMs / 60000);
		const diffHours = Math.floor(diffMs / 3600000);
		const diffDays = Math.floor(diffMs / 86400000);

		let relative = '';
		if (diffMins < 60) {
			relative = `in ${diffMins} minute${diffMins !== 1 ? 's' : ''}`;
		} else if (diffHours < 24) {
			relative = `in ${diffHours} hour${diffHours !== 1 ? 's' : ''}`;
		} else {
			relative = `in ${diffDays} day${diffDays !== 1 ? 's' : ''}`;
		}

		const formatted = date.toLocaleString('en-US', {
			weekday: 'short',
			month: 'short',
			day: 'numeric',
			hour: '2-digit',
			minute: '2-digit'
		});

		return `${formatted} (${relative})`;
	}

	let cronValidation = $derived(validateCronExpression(config.scheduleCron || ''));
	let cronDescription = $derived(getCronDescription(config.scheduleCron || ''));
	let nextRunTimes = $derived(getNextRunTimes(config.scheduleCron || '', 3));

	function handleCronChange(value: string) {
		config.scheduleCron = value;
		const validation = validateCronExpression(value);
		cronError = validation.error;
	}

	function applyCronPreset(preset: { label: string; value: string; description: string }) {
		config.scheduleCron = preset.value;
		cronError = null;
		showCronPresets = false;
		onPlayClickSound();
	}
</script>

<div class="space-y-6">
	<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
		<!-- Agent Name -->
		<div class="gaming-input field-name space-y-2 {errors.name ? 'error-field' : ''}">
			<Label for="name" class="text-sm font-medium flex items-center space-x-2">
				<Target class="w-4 h-4 text-ocean-400" />
				<span>Scraper Name</span>
				<span class="text-red-400">*</span>
			</Label>
			<Input
				id="name"
				bind:value={config.name}
				class="gaming-input border-ocean-600/50 focus:border-ocean-400 focus:ring-ocean-400/30 bg-background/80 transition-all duration-200 {errors.name ? 'border-red-500' : ''}"
				onfocus={() => onInputFocus('name')}
				onblur={() => onInputBlur('name')}
			/>
			{#if errors.name}
				<p class="text-red-400 text-xs flex items-center space-x-1">
					<AlertTriangle class="w-3 h-3" />
					<span>{errors.name}</span>
				</p>
			{/if}
		</div>

		<!-- Target URL with Validation -->
		<div class="gaming-input field-targetUrl space-y-2 {errors.targetUrl ? 'error-field' : ''}">
			<Label for="targetUrl" class="text-sm font-medium flex items-center space-x-2">
				<Globe class="w-4 h-4 text-ocean-400" />
				<span>Target URL</span>
				<span class="text-red-400">*</span>
			</Label>
			<div class="relative">
				<Input
					id="targetUrl"
					bind:value={config.targetUrl}
					class="gaming-input pr-12 border-ocean-600/50 focus:border-ocean-400 focus:ring-ocean-400/30 bg-background/80 {errors.targetUrl ? 'border-red-500' : ''}"
					onfocus={() => onInputFocus('targetUrl')}
					onblur={() => {
						onInputBlur('targetUrl');
						if (config.targetUrl) onValidateUrl(config.targetUrl);
					}}
				/>
				<div class="absolute right-3 top-1/2 -translate-y-1/2">
					{#if isValidating}
						<Activity class="w-4 h-4 text-ocean-400 animate-spin" />
					{:else if validationComplete}
						<CheckCircle class="w-4 h-4 text-green-400" />
					{/if}
				</div>
			</div>
			{#if errors.targetUrl}
				<p class="text-red-400 text-xs flex items-center space-x-1">
					<AlertTriangle class="w-3 h-3" />
					<span>{errors.targetUrl}</span>
				</p>
			{/if}
		</div>
	</div>

	<!-- Mission Brief -->
	<div class="gaming-input field-description space-y-2">
		<Label for="description" class="text-sm font-medium flex items-center space-x-2">
			<Sparkles class="w-4 h-4 text-ocean-400" />
			<span>Mission Brief</span>
		</Label>
		<Textarea
			id="description"
			bind:value={config.description}
			rows={3}
			class="gaming-input border-ocean-600/50 focus:border-ocean-400 focus:ring-ocean-400/30 bg-background/80 resize-none"
			onfocus={() => onInputFocus('description')}
			onblur={() => onInputBlur('description')}
		/>
	</div>

	<div class="grid grid-cols-1 md:grid-cols-2 gap-6">
		<!-- Data Type Selection -->
		<div class="gaming-input space-y-2">
			<Label class="text-sm font-medium flex items-center space-x-2">
				<Database class="w-4 h-4 text-ocean-400" />
				<span>Data Type</span>
			</Label>
			<Select type="single" value={config.dataType} onValueChange={(v: string) => config.dataType = v}>
				<SelectTrigger class="border-ocean-600/50 focus:border-ocean-400">
					<SelectValue placeholder="Select data type" />
				</SelectTrigger>
				<SelectContent>
					<SelectItem value="boat_discovery">Boat Discovery</SelectItem>
					<SelectItem value="boat_specifications">Boat Specifications</SelectItem>
					<SelectItem value="boat_listings">Boat Listings</SelectItem>
					<SelectItem value="generic">Generic</SelectItem>
				</SelectContent>
			</Select>
		</div>

		<!-- Agent Status -->
		<div class="flex items-center justify-between">
			<Label for="isActive" class="text-sm flex items-center space-x-2">
				<Shield class="w-4 h-4 text-ocean-400" />
				<span>Agent Status</span>
			</Label>
			<div class="flex items-center space-x-2">
				<Switch
					id="isActive"
					bind:checked={config.isActive}
					class="data-[state=checked]:bg-ocean-500"
				/>
				<Badge variant={config.isActive ? undefined : "secondary"} class="text-xs">
					{config.isActive ? 'Active' : 'Standby'}
				</Badge>
			</div>
		</div>
	</div>

	<!-- Schedule with Cron Validator -->
	<div class="gaming-input field-scheduleCron space-y-3 col-span-2">
		<div class="flex items-center justify-between">
			<Label for="schedule" class="text-sm flex items-center space-x-2">
				<Clock class="w-4 h-4 text-ocean-400" />
				<span>Mission Schedule (Cron)</span>
			</Label>
			<div class="relative">
				<Button
					variant="outline"
					size="sm"
					onclick={() => {
						showCronPresets = !showCronPresets;
						onPlayClickSound();
					}}
					class="border-ocean-500/50 hover:border-ocean-400 text-ocean-300 text-xs h-7"
				>
					<Calendar class="w-3 h-3 mr-1" />
					Presets
					<ChevronDown class="w-3 h-3 ml-1 {showCronPresets ? 'rotate-180' : ''} transition-transform" />
				</Button>
				{#if showCronPresets}
					<div class="absolute right-0 top-full mt-1 w-64 bg-background border border-ocean-500/30 rounded-lg shadow-lg z-50 max-h-80 overflow-y-auto">
						{#each cronPresets as preset}
							<button
								type="button"
								class="w-full px-3 py-2 text-left hover:bg-ocean-500/10 transition-colors border-b border-ocean-500/10 last:border-b-0"
								onclick={() => applyCronPreset(preset)}
							>
								<div class="text-sm font-medium text-ocean-300">{preset.label}</div>
								<div class="text-xs text-muted-foreground font-mono">{preset.value}</div>
								<div class="text-xs text-muted-foreground mt-0.5">{preset.description}</div>
							</button>
						{/each}
					</div>
				{/if}
			</div>
		</div>

		<div class="relative">
			<Input
				id="schedule"
				value={config.scheduleCron}
				oninput={(e: Event) => handleCronChange((e.target as HTMLInputElement).value)}
				placeholder="0 */6 * * * (every 6 hours)"
				class="text-xs font-mono border-ocean-600/50 focus:border-ocean-400 focus:ring-ocean-400/30 bg-background/80 pr-10 {cronError ? 'border-red-500' : cronValidation.isValid && config.scheduleCron ? 'border-green-500/50' : ''}"
				onfocus={() => onInputFocus('scheduleCron')}
				onblur={() => onInputBlur('scheduleCron')}
			/>
			<div class="absolute right-3 top-1/2 -translate-y-1/2">
				{#if config.scheduleCron && config.scheduleCron.trim()}
					{#if cronValidation.isValid}
						<CheckCircle class="w-4 h-4 text-green-400" />
					{:else}
						<AlertTriangle class="w-4 h-4 text-red-400" />
					{/if}
				{/if}
			</div>
		</div>

		<!-- Cron syntax help -->
		<div class="text-xs text-muted-foreground">
			Format: <code class="bg-muted px-1 rounded">minute hour day month weekday</code>
			<span class="ml-2">
				(<code class="bg-muted px-1 rounded">*</code> = any,
				<code class="bg-muted px-1 rounded">*/n</code> = every n,
				<code class="bg-muted px-1 rounded">a-b</code> = range)
			</span>
		</div>

		<!-- Error message -->
		{#if cronError}
			<div class="flex items-center space-x-2 text-red-400 text-xs bg-red-500/10 border border-red-500/30 rounded-md px-3 py-2">
				<AlertTriangle class="w-4 h-4 flex-shrink-0" />
				<span>{cronError}</span>
			</div>
		{/if}

		<!-- Human-readable description and next run times -->
		{#if config.scheduleCron && cronValidation.isValid}
			<div class="bg-ocean-500/10 border border-ocean-500/30 rounded-md px-3 py-2 space-y-2">
				<div class="flex items-center space-x-2 text-ocean-300 text-sm">
					<Clock class="w-4 h-4" />
					<span class="font-medium">{cronDescription}</span>
				</div>

				{#if nextRunTimes.length > 0}
					<div class="space-y-1">
						<div class="text-xs text-muted-foreground font-medium">Next scheduled runs:</div>
						<div class="space-y-0.5">
							{#each nextRunTimes as runTime, index}
								<div class="text-xs text-ocean-200/80 flex items-center space-x-2">
									<span class="w-4 text-center text-ocean-400">{index + 1}.</span>
									<span>{formatNextRunTime(runTime)}</span>
								</div>
							{/each}
						</div>
					</div>
				{/if}
			</div>
		{/if}
	</div>
</div>

<style>
	.gaming-input:hover {
		transform: translateY(-1px);
		transition: transform 0.2s ease;
	}
</style>
