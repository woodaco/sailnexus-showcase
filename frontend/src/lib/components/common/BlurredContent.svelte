<script lang="ts">
	import { goto } from '$app/navigation';
	import { Lock, Sparkles } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import type { Snippet } from 'svelte';

	interface Props {
		tier?: 'free' | 'pro';
		title?: string;
		description?: string;
		blurAmount?: 'sm' | 'md' | 'lg';
		showOverlay?: boolean;
		children?: Snippet;
	}

	let {
		tier = 'free',
		title = 'Sign Up to Unlock',
		description = 'Create a free account to see this content.',
		blurAmount = 'md',
		showOverlay = true,
		children
	}: Props = $props();

	const blurClasses: Record<string, string> = {
		sm: 'blur-sm',
		md: 'blur-md',
		lg: 'blur-lg'
	};

	function handleSignup() {
		goto('/register');
	}

	function handleUpgrade() {
		goto('/app/subscription');
	}
</script>

<div class="relative overflow-hidden rounded-xl">
	<!-- Blurred Content -->
	<div class="{blurClasses[blurAmount]} select-none pointer-events-none">
		{#if children}
			{@render children()}
		{:else}
			<!-- Default placeholder content -->
			<div class="p-6 bg-neutral-100 dark:bg-neutral-800 space-y-4">
				<div class="h-6 bg-neutral-200 dark:bg-neutral-700 rounded w-3/4"></div>
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-full"></div>
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-5/6"></div>
				<div class="h-4 bg-neutral-200 dark:bg-neutral-700 rounded w-2/3"></div>
				<div class="grid grid-cols-2 gap-4 mt-6">
					<div class="h-16 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
					<div class="h-16 bg-neutral-200 dark:bg-neutral-700 rounded"></div>
				</div>
			</div>
		{/if}
	</div>

	<!-- Overlay CTA -->
	{#if showOverlay}
		<div class="absolute inset-0 flex items-center justify-center bg-white/60 dark:bg-slate-900/60 backdrop-blur-[2px]">
			<div class="text-center p-6 max-w-sm">
				<div class="w-14 h-14 mx-auto mb-4 rounded-2xl flex items-center justify-center {tier === 'pro' ? 'bg-gradient-to-br from-amber-400 to-orange-500' : 'bg-gradient-to-br from-ocean-500 to-aqua-500'}">
					{#if tier === 'pro'}
						<Sparkles class="w-7 h-7 text-white" />
					{:else}
						<Lock class="w-7 h-7 text-white" />
					{/if}
				</div>

				<h3 class="text-xl font-bold text-neutral-900 dark:text-white mb-2">
					{title}
				</h3>
				<p class="text-sm text-neutral-600 dark:text-neutral-400 mb-5">
					{description}
				</p>

				{#if tier === 'pro'}
					<Button
						onclick={handleUpgrade}
						class="bg-gradient-to-r from-amber-500 to-orange-500 hover:from-amber-600 hover:to-orange-600 text-white font-semibold px-6"
					>
						<Sparkles class="w-4 h-4 mr-2" />
						Upgrade to Pro
					</Button>
				{:else}
					<Button onclick={handleSignup} class="font-semibold px-6">
						Create Free Account
					</Button>
				{/if}
			</div>
		</div>
	{/if}
</div>
