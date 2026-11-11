<script lang="ts">
	import {
		Clock,
		Activity,
		Zap,
		Eye,
		Settings,
		Calendar,
		Target,
		CheckCircle,
		AlertTriangle,
		Brain,
		Compass,
		Anchor
	} from '@lucide/svelte';

	interface Props {
		oncronchange?: (value: string) => void;
	}

let { oncronchange }: Props = $props();

	let mode = $state('simple'); // 'simple' or 'advanced'
	let simpleSchedule = $state({
		frequency: 'hourly',
		hour: 0,
		minute: 0,
		dayOfWeek: 1,
		dayOfMonth: 1
	});

	let cronExpression = $state('0 * * * *');
	let cronParts = $state({
		minute: '*',
		hour: '*',
		dayOfMonth: '*',
		month: '*',
		dayOfWeek: '*'
	});

	const frequencies = [
		{ value: 'every-minute', label: '⚡ Every Minute', cron: '* * * * *' },
		{ value: 'hourly', label: '🕐 Every Hour', cron: '0 * * * *' },
		{ value: 'daily', label: '🌅 Daily Schedule', cron: '0 0 * * *' },
		{ value: 'weekly', label: '📅 Weekly Schedule', cron: '0 0 * * 0' },
		{ value: 'monthly', label: '🗓️ Monthly Schedule', cron: '0 0 1 * *' },
		{ value: 'custom', label: '🔧 Custom Schedule', cron: '' }
	];

	const hours = Array.from({ length: 24 }, (_, i) => ({ value: i, label: i.toString().padStart(2, '0') }));
	const minutes = Array.from({ length: 60 }, (_, i) => ({ value: i, label: i.toString().padStart(2, '0') }));
	const daysOfWeek = [
		{ value: 0, label: '☀️ Sunday' },
		{ value: 1, label: '🌙 Monday' },
		{ value: 2, label: '⚔️ Tuesday' },
		{ value: 3, label: '🔥 Wednesday' },
		{ value: 4, label: '⚡ Thursday' },
		{ value: 5, label: '🏴‍☠️ Friday' },
		{ value: 6, label: '🛡️ Saturday' }
	];
	const daysOfMonth = Array.from({ length: 31 }, (_, i) => ({ value: i + 1, label: (i + 1).toString() }));

	// Track previous values to prevent infinite loops
	let previousCronExpression = $state('');
	let isUpdating = $state(false);

	$effect(() => {
		if (isUpdating) return; // Prevent recursive updates
		
		let newCronExpression = '';
		if (mode === 'simple') {
			newCronExpression = buildCronFromSimple();
		} else {
			newCronExpression = buildCronFromParts();
		}
		
		// Only update if the cron expression actually changed
		if (newCronExpression !== previousCronExpression) {
			previousCronExpression = newCronExpression;
			cronExpression = newCronExpression;
			
			// Use a microtask to avoid immediate recursive calls
			queueMicrotask(() => {
				if (!isUpdating) {
					isUpdating = true;
					oncronchange?.(cronExpression);
					isUpdating = false;
				}
			});
		}
	});

	function buildCronFromSimple(): string {
		switch (simpleSchedule.frequency) {
			case 'every-minute':
				return '* * * * *';
			case 'hourly':
				return `${simpleSchedule.minute} * * * *`;
			case 'daily':
				return `${simpleSchedule.minute} ${simpleSchedule.hour} * * *`;
			case 'weekly':
				return `${simpleSchedule.minute} ${simpleSchedule.hour} * * ${simpleSchedule.dayOfWeek}`;
			case 'monthly':
				return `${simpleSchedule.minute} ${simpleSchedule.hour} ${simpleSchedule.dayOfMonth} * *`;
			default:
				return '0 * * * *';
		}
	}

	function buildCronFromParts(): string {
		return `${cronParts.minute} ${cronParts.hour} ${cronParts.dayOfMonth} ${cronParts.month} ${cronParts.dayOfWeek}`;
	}

	function handleFrequencyChange() {
		const frequency = frequencies.find(f => f.value === simpleSchedule.frequency);
		if (frequency && frequency.cron && frequency.cron !== cronExpression) {
			cronExpression = frequency.cron;
			oncronchange?.(cronExpression);
		}
	}

	function parseCronExpression(cron: string) {
		const parts = cron.trim().split(' ');
		if (parts.length === 5) {
			cronParts = {
				minute: parts[0],
				hour: parts[1],
				dayOfMonth: parts[2],
				month: parts[3],
				dayOfWeek: parts[4]
			};
		}
	}

	function getReadableCron(cron: string) {
		const parts = cron.trim().split(' ');
		if (parts.length !== 5) return '🚫 Invalid cron expression';

		const [minute, hour, dayOfMonth, month, dayOfWeek] = parts;

		// Simple patterns
		if (cron === '* * * * *') return '⚡ Every minute - Continuous monitoring';
		if (cron === '0 * * * *') return '🕐 Every hour on the minute';
		if (cron === '0 0 * * *') return '🌅 Daily at midnight';
		if (cron === '0 0 * * 0') return '☀️ Weekly on Sunday at midnight';
		if (cron === '0 0 1 * *') return '🗓️ Monthly on the 1st at midnight';

		// More complex patterns
		let readable = '🏴‍☠️ Execute task ';

		// Minute
		if (minute === '*') {
			readable += 'every minute ';
		} else if (minute.includes('/')) {
			const interval = minute.split('/')[1];
			readable += `every ${interval} minutes `;
		} else {
			readable += `at minute ${minute} `;
		}

		// Hour
		if (hour === '*') {
			readable += 'of every hour ';
		} else if (hour.includes('/')) {
			const interval = hour.split('/')[1];
			readable += `every ${interval} hours `;
		} else {
			readable += `of the ${hour}th hour `;
		}

		// Day of month
		if (dayOfMonth !== '*') {
			readable += `on the ${dayOfMonth}th day `;
		}

		// Month
		if (month !== '*') {
			readable += `of the ${month}th month `;
		}

		// Day of week
		if (dayOfWeek !== '*') {
			const dayNames = ['Sunday', 'Monday', 'Tuesday', 'Wednesday', 'Thursday', 'Friday', 'Saturday'];
			if (dayNames[parseInt(dayOfWeek)]) {
				readable += `on ${dayNames[parseInt(dayOfWeek)]} `;
			}
		}

		return readable.trim();
	}

	function validateCron(cron: string) {
		const parts = cron.trim().split(' ');
		if (parts.length !== 5) return false;

		const ranges = [
			{ min: 0, max: 59 }, // minute
			{ min: 0, max: 23 }, // hour
			{ min: 1, max: 31 }, // day of month
			{ min: 1, max: 12 }, // month
			{ min: 0, max: 6 }   // day of week
		];

		return parts.every((part: string, index: number) => {
			if (part === '*') return true;
			
			// Handle ranges like 0-30
			if (part.includes('-')) {
				const [start, end] = part.split('-').map(Number);
				return start >= ranges[index].min && end <= ranges[index].max && start <= end;
			}
			
			// Handle intervals like */5
			if (part.includes('/')) {
				const [base, interval] = part.split('/');
				if (base === '*') return !isNaN(Number(interval));
				return !isNaN(Number(base)) && !isNaN(Number(interval));
			}
			
			// Handle lists like 1,3,5
			if (part.includes(',')) {
				return part.split(',').every((p: string) => {
					const num = Number(p);
					return !isNaN(num) && num >= ranges[index].min && num <= ranges[index].max;
				});
			}
			
			// Single number
			const num = Number(part);
			return !isNaN(num) && num >= ranges[index].min && num <= ranges[index].max;
		});
	}

	let isValidCron = $derived(validateCron(cronExpression));
	let readableCron = $derived(getReadableCron(cronExpression));
</script>

<!-- 🏴‍☠️ Cron Schedule Builder Interface -->
<div class="bg-gradient-to-br from-slate-800 via-slate-700 to-purple-900 rounded-xl shadow-2xl border-2 border-purple-500/30 p-8 relative overflow-hidden">
	<!-- Background Pattern -->
	<div class="absolute inset-0 opacity-10">
		<div class="absolute inset-0 bg-gradient-to-br from-purple-500/20 via-transparent to-cyan-500/20"></div>
		<div class="absolute inset-0" style="background-image: radial-gradient(circle at 25% 25%, rgba(147, 51, 234, 0.1) 0%, transparent 50%), radial-gradient(circle at 75% 75%, rgba(6, 182, 212, 0.1) 0%, transparent 50%);"></div>
	</div>
	
	<!-- Header -->
	<div class="flex items-center justify-between mb-8 relative z-10">
		<div class="flex items-center space-x-4">
			<div class="p-3 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-xl shadow-lg relative overflow-hidden">
				<div class="absolute inset-0 bg-gradient-to-br from-purple-400/30 to-cyan-400/30 animate-pulse"></div>
				<Clock class="w-8 h-8 text-white relative z-10" />
			</div>
			<div>
				<h3 class="text-2xl font-bold text-transparent bg-gradient-to-r from-purple-300 via-cyan-300 to-purple-300 bg-clip-text">
					Cron Schedule Builder
				</h3>
				<p class="text-purple-200 font-mono text-sm">
					🏴‍☠️ Configure automated scheduling for data collection and processing 🏴‍☠️
				</p>
			</div>
		</div>
		
		<!-- Mode Toggle -->
		<div class="flex items-center space-x-2 bg-slate-700/50 rounded-xl p-2 border border-purple-500/30">
			<button
				type="button"
				class="flex items-center space-x-2 px-4 py-2 text-sm font-bold rounded-lg transition-all duration-300 {mode === 'simple' ? 'bg-gradient-to-r from-purple-600 to-cyan-600 text-white shadow-lg' : 'text-purple-300 hover:text-white hover:bg-slate-600'}"
				onclick={() => mode = 'simple'}
			>
				<Brain class="w-4 h-4" />
				<span class="font-mono">SIMPLE</span>
			</button>
			<button
				type="button"
				class="flex items-center space-x-2 px-4 py-2 text-sm font-bold rounded-lg transition-all duration-300 {mode === 'advanced' ? 'bg-gradient-to-r from-purple-600 to-cyan-600 text-white shadow-lg' : 'text-purple-300 hover:text-white hover:bg-slate-600'}"
				onclick={() => mode = 'advanced'}
			>
				<Settings class="w-4 h-4" />
				<span class="font-mono">ADVANCED</span>
			</button>
		</div>
	</div>
	
	<div class="space-y-8 relative z-10">

	{#if mode === 'simple'}
		<!-- Simple Mode -->
		<div class="space-y-6">
			<div class="flex items-center space-x-3 mb-6">
				<div class="p-2 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-lg">
					<Brain class="w-5 h-5 text-white" />
				</div>
				<h4 class="text-xl font-bold text-transparent bg-gradient-to-r from-purple-300 to-cyan-300 bg-clip-text">
					Schedule Configuration
				</h4>
			</div>
			
			<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-6">
				<!-- Frequency -->
				<div class="space-y-2">
					<label for="frequency" class="text-cyan-300 font-bold flex items-center space-x-2">
						<Compass class="w-4 h-4" />
						<span>Frequency</span>
					</label>
					<select
						id="frequency"
						bind:value={simpleSchedule.frequency}
						onchange={handleFrequencyChange}
						class="w-full px-4 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
					>
						{#each frequencies.filter(f => f.value !== 'custom') as frequency}
							<option value={frequency.value}>{frequency.label}</option>
						{/each}
					</select>
				</div>

				<!-- Hour (for daily, weekly, monthly) -->
				{#if ['daily', 'weekly', 'monthly'].includes(simpleSchedule.frequency)}
					<div class="space-y-2">
						<label for="hour" class="text-cyan-300 font-bold flex items-center space-x-2">
							<Clock class="w-4 h-4" />
							<span>Hour</span>
						</label>
						<select
							id="hour"
							bind:value={simpleSchedule.hour}
							class="w-full px-4 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						>
							{#each hours as hour}
								<option value={hour.value}>⚡ {hour.label}:00</option>
							{/each}
						</select>
					</div>
				{/if}

				<!-- Minute (for hourly, daily, weekly, monthly) -->
				{#if ['hourly', 'daily', 'weekly', 'monthly'].includes(simpleSchedule.frequency)}
					<div class="space-y-2">
						<label for="minute" class="text-cyan-300 font-bold flex items-center space-x-2">
							<Target class="w-4 h-4" />
							<span>Minute</span>
						</label>
						<select
							id="minute"
							bind:value={simpleSchedule.minute}
							class="w-full px-4 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						>
							{#each minutes.filter((_, i) => i % 5 === 0) as minute}
								<option value={minute.value}>🎯 :{minute.label}</option>
							{/each}
						</select>
					</div>
				{/if}

				<!-- Day of Week (for weekly) -->
				{#if simpleSchedule.frequency === 'weekly'}
					<div class="space-y-2">
						<label for="dayOfWeek" class="text-cyan-300 font-bold flex items-center space-x-2">
							<Calendar class="w-4 h-4" />
							<span>Day</span>
						</label>
						<select
							id="dayOfWeek"
							bind:value={simpleSchedule.dayOfWeek}
							class="w-full px-4 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						>
							{#each daysOfWeek as day}
								<option value={day.value}>{day.label}</option>
							{/each}
						</select>
					</div>
				{/if}

				<!-- Day of Month (for monthly) -->
				{#if simpleSchedule.frequency === 'monthly'}
					<div class="space-y-2">
						<label for="dayOfMonth" class="text-cyan-300 font-bold flex items-center space-x-2">
							<Anchor class="w-4 h-4" />
							<span>Date</span>
						</label>
						<select
							id="dayOfMonth"
							bind:value={simpleSchedule.dayOfMonth}
							class="w-full px-4 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						>
							{#each daysOfMonth as day}
								<option value={day.value}>⚓ {day.label}</option>
							{/each}
						</select>
					</div>
				{/if}
			</div>
		</div>
	{:else}
		<!-- Advanced Mode -->
		<div class="space-y-6">
			<div class="flex items-center space-x-3 mb-6">
				<div class="p-2 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-lg">
					<Settings class="w-5 h-5 text-white" />
				</div>
				<h4 class="text-xl font-bold text-transparent bg-gradient-to-r from-cyan-300 to-purple-300 bg-clip-text">
					Advanced Cron Configuration
				</h4>
			</div>
			
			<div class="grid grid-cols-5 gap-4">
				<div class="space-y-2">
					<label for="minute-advanced" class="text-cyan-300 font-bold flex items-center space-x-2">
						<Target class="w-4 h-4" />
						<span>Minute</span>
					</label>
					<input
						id="minute-advanced"
						type="text"
						bind:value={cronParts.minute}
						class="w-full px-3 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						placeholder="0-59"
					/>
					<p class="text-xs text-purple-300 font-mono">Range: 0-59</p>
				</div>
				<div class="space-y-2">
					<label for="hour-advanced" class="text-cyan-300 font-bold flex items-center space-x-2">
						<Clock class="w-4 h-4" />
						<span>Hour</span>
					</label>
					<input
						id="hour-advanced"
						type="text"
						bind:value={cronParts.hour}
						class="w-full px-3 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						placeholder="0-23"
					/>
					<p class="text-xs text-purple-300 font-mono">Range: 0-23</p>
				</div>
				<div class="space-y-2">
					<label for="day-advanced" class="text-cyan-300 font-bold flex items-center space-x-2">
						<Calendar class="w-4 h-4" />
						<span>Day</span>
					</label>
					<input
						id="day-advanced"
						type="text"
						bind:value={cronParts.dayOfMonth}
						class="w-full px-3 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						placeholder="1-31"
					/>
					<p class="text-xs text-purple-300 font-mono">Range: 1-31</p>
				</div>
				<div class="space-y-2">
					<label for="month-advanced" class="text-cyan-300 font-bold flex items-center space-x-2">
						<Anchor class="w-4 h-4" />
						<span>Month</span>
					</label>
					<input
						id="month-advanced"
						type="text"
						bind:value={cronParts.month}
						class="w-full px-3 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						placeholder="1-12"
					/>
					<p class="text-xs text-purple-300 font-mono">Range: 1-12</p>
				</div>
				<div class="space-y-2">
					<label for="weekday-advanced" class="text-cyan-300 font-bold flex items-center space-x-2">
						<Compass class="w-4 h-4" />
						<span>Weekday</span>
					</label>
					<input
						id="weekday-advanced"
						type="text"
						bind:value={cronParts.dayOfWeek}
						class="w-full px-3 py-3 border-2 border-purple-600/30 rounded-lg bg-slate-700 text-purple-100 focus:border-cyan-400 focus:ring-2 focus:ring-cyan-500/20 transition-all font-mono"
						placeholder="0-6"
					/>
					<p class="text-xs text-purple-300 font-mono">Range: 0-6 (Sun-Sat)</p>
				</div>
			</div>

			<div class="bg-slate-700/50 rounded-lg p-4 border border-purple-500/30">
				<div class="flex items-center space-x-2 mb-3">
					<Activity class="w-4 h-4 text-purple-400" />
					<span class="text-sm font-bold text-purple-300 font-mono">CRON EXPRESSION SYNTAX:</span>
				</div>
				<div class="text-xs text-purple-200 space-y-1 font-mono">
					<p>• <code class="bg-slate-600 px-1 rounded text-cyan-300">*</code> = any value</p>
					<p>• <code class="bg-slate-600 px-1 rounded text-cyan-300">-</code> = temporal range (e.g., 1-5)</p>
					<p>• <code class="bg-slate-600 px-1 rounded text-cyan-300">,</code> = list (e.g., 1,3,5)</p>
					<p>• <code class="bg-slate-600 px-1 rounded text-cyan-300">/</code> = step (e.g., */2 = every 2)</p>
				</div>
			</div>
		</div>
	{/if}

	<!-- Cron Expression Display -->
	<div class="bg-gradient-to-br from-slate-700/80 to-purple-900/40 rounded-xl p-6 border-2 border-purple-500/30 relative overflow-hidden">
		<!-- Background -->
		<div class="absolute inset-0 opacity-10">
			<div class="absolute inset-0 bg-gradient-to-br from-purple-500/20 via-transparent to-cyan-500/20"></div>
		</div>
		
		<div class="flex items-center justify-between mb-4 relative z-10">
			<div class="flex items-center space-x-3">
				<div class="p-2 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-lg">
					<Eye class="w-5 h-5 text-white" />
				</div>
				<label for="cron-expression" class="text-lg font-bold text-cyan-300">Cron Expression:</label>
			</div>
			<span class="flex items-center space-x-2 text-sm px-3 py-2 rounded-lg font-mono font-bold {isValidCron ? 'bg-green-700/50 text-green-300 border border-green-500/30' : 'bg-red-700/50 text-red-300 border border-red-500/30'}">
				{#if isValidCron}
					<CheckCircle class="w-4 h-4" />
					<span>VALID</span>
				{:else}
					<AlertTriangle class="w-4 h-4" />
					<span>INVALID</span>
				{/if}
			</span>
		</div>
		<div class="p-4 bg-slate-800 border-2 border-cyan-500/30 rounded-lg relative z-10">
			<code class="block w-full text-lg font-mono text-cyan-100 bg-transparent">
				{cronExpression}
			</code>
		</div>
		{#if isValidCron}
			<div class="mt-4 p-4 bg-slate-700/50 rounded-lg border border-purple-500/30 relative z-10">
				<div class="flex items-center space-x-2 mb-2">
					<Brain class="w-4 h-4 text-purple-400" />
					<span class="text-sm font-bold text-purple-300 font-mono">READABLE FORMAT:</span>
				</div>
				<p class="text-purple-100 font-mono text-sm leading-relaxed">
					{readableCron}
				</p>
			</div>
		{/if}
	</div>

	<!-- Quick Presets -->
	<div class="border-t-2 border-purple-500/30 pt-6 relative z-10">
		<div class="flex items-center space-x-3 mb-6">
			<div class="p-2 bg-gradient-to-br from-purple-600 to-cyan-600 rounded-lg">
				<Zap class="w-5 h-5 text-white" />
			</div>
			<h3 class="text-lg font-bold text-transparent bg-gradient-to-r from-purple-300 to-cyan-300 bg-clip-text">
				Quick Preset Schedules
			</h3>
		</div>
		<div class="grid grid-cols-2 md:grid-cols-4 lg:grid-cols-7 gap-3">
			{#each [
				{ label: '⚡ Every 5min', cron: '*/5 * * * *' },
				{ label: '🕐 Every 15min', cron: '*/15 * * * *' },
				{ label: '⏰ Every 30min', cron: '*/30 * * * *' },
				{ label: '🌙 Every hour', cron: '0 * * * *' },
				{ label: '🔥 Every 6hrs', cron: '0 */6 * * *' },
				{ label: '🌅 Daily 2AM', cron: '0 2 * * *' },
				{ label: '☀️ Sun 3AM', cron: '0 3 * * 0' }
			] as preset}
				<button
					type="button"
					class="group relative px-3 py-3 text-xs font-bold rounded-lg border-2 transition-all duration-300 font-mono {cronExpression === preset.cron ? 'bg-gradient-to-r from-purple-600 to-cyan-600 text-white border-purple-400 shadow-lg' : 'bg-slate-700 text-purple-300 border-purple-600/30 hover:bg-gradient-to-r hover:from-purple-700/50 hover:to-cyan-700/50 hover:text-white hover:border-cyan-400/50'}"
					onclick={() => {
						cronExpression = preset.cron;
						parseCronExpression(preset.cron);
						oncronchange?.(preset.cron);
					}}
				>
					{preset.label}
				</button>
			{/each}
		</div>
	</div>
	</div>
</div>