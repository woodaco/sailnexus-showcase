<script lang="ts">
	interface Props {
		firstName?: string;
		lastName?: string;
		avatar?: string;
		size?: 'sm' | 'md' | 'lg';
	}

	const { firstName = '', lastName = '', avatar, size = 'md' }: Props = $props();

	// `$derived` so the initial recomputes when firstName/lastName change
	// after mount. The previous `const initial = ...` captured only the
	// initial prop values and would stay stale after authStore hydrated
	// (see svelte-check `state_referenced_locally` warning).
	const initial = $derived(
		firstName?.trim().charAt(0).toUpperCase() ||
		lastName?.trim().charAt(0).toUpperCase() ||
		'U'
	);

	const sizeClasses = {
		sm: 'w-6 h-6 text-xs',
		md: 'w-8 h-8 text-sm',
		lg: 'w-10 h-10 text-base'
	};
</script>

<div class="relative cursor-pointer" data-testid="user-avatar">
	{#if avatar}
		<img
			src={avatar}
			alt="Profile"
			class="{sizeClasses[size]} rounded-full object-cover"
		/>
	{:else}
		<div class="{sizeClasses[size]} rounded-full bg-gradient-to-br from-cyan-500 to-ocean-600 dark:from-cyan-400 dark:to-ocean-500 flex items-center justify-center text-white font-bold">
			{initial}
		</div>
	{/if}
</div>
