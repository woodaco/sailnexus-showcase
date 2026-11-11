<script lang="ts">
	import { User, Sailboat, Globe, FileText } from '@lucide/svelte';

	interface Props {
		userListingsCount: number;
		userBoatsCount: number;
		extractedListingsCount: number;
		extractedBoatsCount: number;
	}

	let {
		userListingsCount,
		userBoatsCount,
		extractedListingsCount,
		extractedBoatsCount
	}: Props = $props();
</script>

<div class="grid grid-cols-2 lg:grid-cols-4 gap-4">
	<div class="cyber-card p-4">
		<div class="flex items-center gap-3">
			<div class="p-2 bg-blue-500/20 rounded-lg">
				<User class="w-5 h-5 text-blue-400" />
			</div>
			<div>
				<p class="text-2xl font-bold text-cyan-100">{userListingsCount}</p>
				<p class="text-xs text-cyan-300/70">User Listings</p>
			</div>
		</div>
	</div>
	<div class="cyber-card p-4">
		<div class="flex items-center gap-3">
			<div class="p-2 bg-green-500/20 rounded-lg">
				<Sailboat class="w-5 h-5 text-green-400" />
			</div>
			<div>
				<p class="text-2xl font-bold text-cyan-100">{userBoatsCount}</p>
				<p class="text-xs text-cyan-300/70">User Boats</p>
			</div>
		</div>
	</div>
	<div class="cyber-card p-4">
		<div class="flex items-center gap-3">
			<div class="p-2 bg-purple-500/20 rounded-lg">
				<Globe class="w-5 h-5 text-purple-400" />
			</div>
			<div>
				<p class="text-2xl font-bold text-cyan-100">{extractedListingsCount}</p>
				<p class="text-xs text-cyan-300/70">Extracted Listings</p>
			</div>
		</div>
	</div>
	<div class="cyber-card p-4">
		<div class="flex items-center gap-3">
			<div class="p-2 bg-orange-500/20 rounded-lg">
				<FileText class="w-5 h-5 text-orange-400" />
			</div>
			<div>
				<p class="text-2xl font-bold text-cyan-100">{extractedBoatsCount}</p>
				<p class="text-xs text-cyan-300/70">Extracted Boats</p>
			</div>
		</div>
	</div>
</div>
