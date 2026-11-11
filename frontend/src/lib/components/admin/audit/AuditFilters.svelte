<script lang="ts">
	interface Filters {
		search: string;
		action: string;
		userId: string;
		entityType: string;
		startDate: string;
		endDate: string;
	}

	interface Props {
		filters: Filters;
		onChange: () => void | Promise<void>;
	}

	let { filters = $bindable(), onChange }: Props = $props();
</script>

<div class="cyber-card p-6 data-stream relative overflow-hidden group">
	<div class="absolute inset-0 bg-gradient-to-br from-indigo-500/8 via-purple-500/5 to-cyan-500/8 group-hover:from-indigo-500/15 group-hover:via-purple-500/10 group-hover:to-cyan-500/15 transition-all duration-500"></div>

	<!-- Filter Decorations -->
	<div class="absolute top-2 left-2 w-6 h-6 opacity-20">
		<div class="w-full h-full border border-indigo-400/40 rotate-45">
			<div class="absolute inset-1 border border-indigo-400/20 -rotate-90"></div>
		</div>
	</div>
	<div class="absolute bottom-2 right-2 w-4 h-4 opacity-15">
		<div class="w-full h-full border border-cyan-400/40 -rotate-45">
			<div class="absolute inset-1 border border-cyan-400/20 rotate-90"></div>
		</div>
	</div>

	<div class="relative">
		<div class="flex items-center mb-6">
			<svg class="w-6 h-6 text-indigo-400 mr-3 animate-pulse" fill="none" stroke="currentColor" viewBox="0 0 24 24">
				<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M3 4a1 1 0 011-1h16a1 1 0 011 1v2.586a1 1 0 01-.293.707l-6.414 6.414a1 1 0 00-.293.707V17l-4 4v-6.586a1 1 0 00-.293-.707L3.293 7.293A1 1 0 013 6.586V4z" />
			</svg>
			<h3 class="holographic-text text-lg font-semibold">Filter Options</h3>
			<div class="ml-auto flex items-center space-x-2">
				<div class="w-2 h-2 bg-indigo-400 rounded-full animate-ping"></div>
				<span class="text-xs text-indigo-300/70 font-mono">Active</span>
			</div>
		</div>

		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 xl:grid-cols-6 gap-4">
			<!-- Search -->
			<div class="xl:col-span-2">
				<label for="search-audit-logs" class="block text-sm font-medium text-cyan-300/90 mb-2">Search</label>
				<div class="relative">
					<input
						id="search-audit-logs"
						type="text"
						bind:value={filters.search}
						oninput={onChange}
						placeholder="Search actions, users, entities..."
						class="cyber-input w-full pl-10 pr-3 py-2"
					/>
					<svg class="absolute left-3 top-2.5 h-4 w-4 text-cyan-400/70" fill="none" stroke="currentColor" viewBox="0 0 24 24">
						<path stroke-linecap="round" stroke-linejoin="round" stroke-width="2" d="M21 21l-6-6m2-5a7 7 0 11-14 0 7 7 0 0114 0z" />
					</svg>
				</div>
			</div>

			<!-- Action Type -->
			<div>
				<label for="action-filter" class="block text-sm font-medium text-purple-300/90 mb-2">Action Type</label>
				<select
					id="action-filter"
					bind:value={filters.action}
					onchange={onChange}
					class="cyber-select w-full"
				>
					<option value="">All Actions</option>
					<option value="Login">User Login</option>
					<option value="Create">Create</option>
					<option value="Update">Update</option>
					<option value="Delete">Delete</option>
					<option value="Start">Start Process</option>
					<option value="Stop">Stop Process</option>
				</select>
			</div>

			<!-- Entity Type -->
			<div>
				<label for="entity-type-filter" class="block text-sm font-medium text-emerald-300/90 mb-2">Entity Type</label>
				<select
					id="entity-type-filter"
					bind:value={filters.entityType}
					onchange={onChange}
					class="cyber-select w-full"
				>
					<option value="">All Entities</option>
					<option value="ScraperConfiguration">Scraper Configuration</option>
					<option value="User">User Account</option>
					<option value="ScraperAlert">Scraper Alert</option>
				</select>
			</div>

			<!-- Start Date -->
			<div>
				<label for="start-date-filter" class="block text-sm font-medium text-amber-300/90 mb-2">Start Date</label>
				<input
					id="start-date-filter"
					type="date"
					bind:value={filters.startDate}
					onchange={onChange}
					class="cyber-input w-full"
				/>
			</div>

			<!-- End Date -->
			<div>
				<label for="end-date-filter" class="block text-sm font-medium text-red-300/90 mb-2">End Date</label>
				<input
					id="end-date-filter"
					type="date"
					bind:value={filters.endDate}
					onchange={onChange}
					class="cyber-input w-full"
				/>
			</div>
		</div>
	</div>
</div>

<style>
	.holographic-text {
		text-shadow: 0 0 10px rgba(96, 165, 250, 0.3);
	}

	.cyber-input {
		background-color: rgb(255 255 255);
		border: 2px solid rgb(209 213 219);
		color: rgb(17 24 39);
		border-radius: 0.5rem;
		transition: all 0.3s;
	}

	.cyber-input::placeholder {
		color: rgba(107, 114, 128, 0.7);
	}

	.cyber-input:focus {
		border-color: rgb(59 130 246);
		box-shadow: 0 0 0 2px rgb(59 130 246);
		background-color: rgb(249 250 251);
	}

	:global(.dark) .cyber-input {
		background-color: rgb(30 41 59);
		border-color: rgb(71 85 105);
		color: rgb(165 243 252);
	}

	:global(.dark) .cyber-input::placeholder {
		color: rgba(165, 243, 252, 0.5);
	}

	:global(.dark) .cyber-input:focus {
		border-color: rgb(34 211 238);
		box-shadow: 0 0 0 2px rgb(6 182 212);
		background-color: rgb(51 65 85);
	}

	.cyber-select {
		background-color: rgb(255 255 255);
		border: 2px solid rgb(209 213 219);
		color: rgb(17 24 39);
		border-radius: 0.5rem;
		transition: all 0.3s;
	}

	.cyber-select:focus {
		border-color: rgb(59 130 246);
		box-shadow: 0 0 0 2px rgb(59 130 246);
		background-color: rgb(249 250 251);
	}

	:global(.dark) .cyber-select {
		background-color: rgb(30 41 59);
		border-color: rgb(71 85 105);
		color: rgb(165 243 252);
	}

	:global(.dark) .cyber-select:focus {
		border-color: rgb(34 211 238);
		box-shadow: 0 0 0 2px rgb(6 182 212);
		background-color: rgb(51 65 85);
	}
</style>
