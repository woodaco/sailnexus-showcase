<script lang="ts">
	import { goto } from '$app/navigation';
	import { fade, scale } from 'svelte/transition';
	import { X, Lock, Sparkles, Heart, Bell, BarChart3, GitCompare, History, Ship, MapPin, Route, Mail, Phone } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';
	import { focusTrap } from '$lib/actions/focusTrap';

	interface Props {
		feature: string;
		variant?: 'inline' | 'modal' | 'banner';
		tier?: 'free' | 'pro';
		isOpen?: boolean;
		onClose?: () => void;
	}

	let {
		feature,
		variant = 'inline',
		tier = 'free',
		isOpen = true,
		onClose
	}: Props = $props();

	const featureIcons: Record<string, typeof Heart> = {
		'favorites': Heart,
		'save': Heart,
		'alerts': Bell,
		'price alerts': Bell,
		'compare': GitCompare,
		'comparison': GitCompare,
		'deal score': BarChart3,
		'deal analysis': BarChart3,
		'ai analysis': Sparkles,
		'market insights': BarChart3,
		'price-history': History,
		'price history': History,
		'similar-boats': Ship,
		'similar boats': Ship,
		'location-score': MapPin,
		'location score': MapPin,
		'location intelligence': MapPin,
		'travel-analysis': Route,
		'travel analysis': Route,
		'travel': Route,
		'contact': Phone,
		'contact broker': Phone,
		'survey': Mail,
		'financing': BarChart3,
		'pdf': Lock,
	};

	const featureDescriptions: Record<string, { title: string; description: string }> = {
		'favorites': {
			title: 'Save Your Favorites',
			description: 'Create a free account to save boats and track them across sessions.'
		},
		'save': {
			title: 'Save Your Favorites',
			description: 'Create a free account to save boats and access them anytime.'
		},
		'alerts': {
			title: 'Get Price Alerts',
			description: 'Sign up to receive notifications when prices drop on boats you love.'
		},
		'price alerts': {
			title: 'Set Price Alerts',
			description: 'Create an account to get notified when boats match your criteria or drop in price.'
		},
		'compare': {
			title: 'Compare Boats Side-by-Side',
			description: 'Sign up to compare up to 4 boats with detailed specifications.'
		},
		'comparison': {
			title: 'Compare Boats',
			description: 'Create a free account to use our powerful comparison tools.'
		},
		'deal score': {
			title: 'Unlock Deal Scores',
			description: 'Upgrade to Pro to see AI-powered deal analysis and market insights.'
		},
		'deal analysis': {
			title: 'AI Deal Analysis',
			description: 'Get Pro access to unlock detailed AI analysis of every listing.'
		},
		'ai analysis': {
			title: 'AI-Powered Insights',
			description: 'Upgrade to Pro for advanced AI analysis and recommendations.'
		},
		'market insights': {
			title: 'Market Insights',
			description: 'Get Pro access to unlock detailed market trends and pricing analytics.'
		},
		'price-history': {
			title: 'Track Price Changes',
			description: 'See the complete price history and get notified when this boat drops in price.'
		},
		'price history': {
			title: 'Track Price Changes',
			description: 'See the complete price history and get notified when this boat drops in price.'
		},
		'similar-boats': {
			title: 'Discover Similar Boats',
			description: 'Compare this listing to similar boats and find the best deal.'
		},
		'similar boats': {
			title: 'Discover Similar Boats',
			description: 'Compare this listing to similar boats and find the best deal.'
		},
		'location-score': {
			title: 'Location Intelligence',
			description: 'See marina proximity, cruising grounds, and local market demand.'
		},
		'location score': {
			title: 'Location Intelligence',
			description: 'See marina proximity, cruising grounds, and local market demand.'
		},
		'location intelligence': {
			title: 'Location Intelligence',
			description: 'See marina proximity, cruising grounds, and local market demand.'
		},
		'travel-analysis': {
			title: 'Plan Your Visit',
			description: 'Calculate driving, flying, and shipping costs to view this boat.'
		},
		'travel analysis': {
			title: 'Plan Your Visit',
			description: 'Calculate driving, flying, and shipping costs to view this boat.'
		},
		'travel': {
			title: 'Plan Your Visit',
			description: 'Calculate driving, flying, and shipping costs to view this boat.'
		},
		'contact': {
			title: 'Contact the Broker',
			description: 'Create a free account to message brokers and schedule viewings.'
		},
		'contact broker': {
			title: 'Contact the Broker',
			description: 'Create a free account to message brokers and schedule viewings.'
		},
		'survey': {
			title: 'Request a Survey',
			description: 'Sign up to request professional marine surveys on listings you love.'
		},
		'financing': {
			title: 'Get Financing Quote',
			description: 'Create an account to get pre-qualified boat financing estimates.'
		},
		'pdf': {
			title: 'Download Listing PDF',
			description: 'Sign up to download detailed PDFs of boat listings for offline reference.'
		}
	};

	const Icon = $derived(featureIcons[feature.toLowerCase()] || Lock);
	const content = $derived(featureDescriptions[feature.toLowerCase()] || {
		title: `Unlock ${feature}`,
		description: tier === 'pro'
			? `Upgrade to Pro to access ${feature} and more premium features.`
			: `Create a free account to access ${feature} and more.`
	});

	function handleSignup() {
		goto('/register');
	}

	function handleLogin() {
		goto('/login');
	}

	function handleUpgrade() {
		goto('/pricing');
	}

	function handleClose() {
		if (onClose) onClose();
	}

	$effect(() => {
		if (!isOpen || variant !== 'modal' || !onClose) return;
		const handleWindowKey = (e: KeyboardEvent) => {
			if (e.key === 'Escape') handleClose();
		};
		window.addEventListener('keydown', handleWindowKey);
		return () => window.removeEventListener('keydown', handleWindowKey);
	});
</script>

{#if isOpen}
	{#if variant === 'inline'}
		<div class="flex items-center gap-3 p-3 bg-ocean-50 dark:bg-ocean-950/50 border border-ocean-200 dark:border-ocean-800 rounded-xl">
			<div class="flex-shrink-0 w-10 h-10 bg-ocean-100 dark:bg-ocean-900 rounded-lg flex items-center justify-center">
				<Icon class="w-5 h-5 text-ocean-600 dark:text-ocean-400" />
			</div>
			<div class="flex-1 min-w-0">
				<p class="text-sm font-medium text-ocean-900 dark:text-ocean-100">{content.title}</p>
				<p class="text-xs text-ocean-600 dark:text-ocean-400 truncate">{content.description}</p>
			</div>
			{#if tier === 'pro'}
				<Button onclick={handleUpgrade} size="sm" class="flex-shrink-0 bg-gradient-to-r from-amber-500 to-orange-500 hover:from-amber-600 hover:to-orange-600 text-white active:scale-[0.97] transition-transform duration-150">
					<Sparkles class="w-4 h-4 mr-1" />
					Upgrade
				</Button>
			{:else}
				<Button onclick={handleSignup} size="sm" class="flex-shrink-0">
					Sign Up Free
				</Button>
			{/if}
		</div>

	{:else if variant === 'banner'}
		<div
			class="fixed bottom-0 left-0 right-0 z-50 bg-ocean-600 dark:bg-gradient-to-r dark:from-ocean-800 dark:via-aqua-800 dark:to-coral-800 text-white shadow-2xl"
			transition:fade={{ duration: 200 }}
		>
			<div class="container-wide py-4">
				<div class="flex flex-col sm:flex-row items-center justify-between gap-4">
					<div class="flex items-center gap-3">
						<div class="w-12 h-12 bg-white/20 rounded-xl flex items-center justify-center backdrop-blur-sm">
							<Icon class="w-6 h-6 text-white" />
						</div>
						<div>
							<h3 class="font-semibold text-lg">{content.title}</h3>
							<p class="text-white/80 text-sm">{content.description}</p>
						</div>
					</div>
					<div class="flex items-center gap-3">
						{#if tier === 'pro'}
							<Button onclick={handleUpgrade} class="bg-card text-ocean-700 hover:bg-ocean-50 font-semibold active:scale-[0.97] transition-transform duration-150">
								<Sparkles class="w-4 h-4 mr-2" />
								Upgrade to Pro
							</Button>
						{:else}
							<Button onclick={handleLogin} variant="outline" class="border-white/50 text-white hover:bg-white/10 active:scale-[0.97] transition-transform duration-150">
								Sign In
							</Button>
							<Button onclick={handleSignup} class="bg-card text-ocean-700 hover:bg-ocean-50 font-semibold active:scale-[0.97] transition-transform duration-150">
								Create Free Account
							</Button>
						{/if}
						{#if onClose}
							<button type="button" onclick={handleClose} class="p-2 hover:bg-white/10 rounded-lg hover:scale-110 active:scale-90 transition-all duration-200" aria-label="Close signup prompt">
								<X class="w-5 h-5" />
							</button>
						{/if}
					</div>
				</div>
			</div>
		</div>

	{:else if variant === 'modal'}
		<div
			class="fixed inset-0 z-50 flex items-center justify-center p-4"
			transition:fade={{ duration: 200 }}
		>
			<!-- Backdrop -->
			<div
				class="absolute inset-0 bg-black/60 backdrop-blur-sm"
				onclick={handleClose}
				onkeydown={(e) => { if (e.key === 'Enter' || e.key === ' ') handleClose(); }}
				role="button"
				tabindex="-1"
				aria-label="Close dialog"
			></div>

			<!-- Modal Content -->
			<div
				class="relative bg-card dark:bg-slate-900 rounded-2xl shadow-2xl max-w-md w-full overflow-hidden"
				role="dialog"
				aria-modal="true"
				aria-label={content.title}
				transition:scale={{ duration: 200, start: 0.95 }}
				use:focusTrap={isOpen && variant === 'modal'}
			>
				<!-- Header with gradient -->
				<div class="bg-gradient-to-r from-ocean-500 via-aqua-500 to-coral-500 p-6 text-white text-center">
					<div class="w-16 h-16 bg-white/20 rounded-2xl flex items-center justify-center mx-auto mb-4 backdrop-blur-sm">
						<Icon class="w-8 h-8 text-white" />
					</div>
					<h2 class="text-2xl font-bold">{content.title}</h2>
				</div>

				<!-- Body -->
				<div class="p-6">
					<p class="text-neutral-600 dark:text-neutral-300 text-center mb-6">
						{content.description}
					</p>

					{#if tier === 'pro'}
						<div class="space-y-3">
							<Button onclick={handleUpgrade} class="w-full bg-gradient-to-r from-amber-500 to-orange-500 hover:from-amber-600 hover:to-orange-600 text-white font-semibold py-3 active:scale-[0.97] transition-transform duration-150">
								<Sparkles class="w-5 h-5 mr-2" />
								Upgrade to Pro
							</Button>
							<p class="text-center text-sm text-neutral-500 dark:text-neutral-400">
								Unlock all premium features
							</p>
						</div>
					{:else}
						<div class="space-y-3">
							<Button onclick={handleSignup} class="w-full py-3 font-semibold active:scale-[0.97] transition-transform duration-150">
								Create Free Account
							</Button>
							<div class="text-center">
								<span class="text-sm text-neutral-500 dark:text-neutral-400">Already have an account? </span>
								<button type="button" onclick={handleLogin} class="text-sm text-ocean-600 dark:text-ocean-400 hover:underline font-medium">
									Sign In
								</button>
							</div>
						</div>
					{/if}
				</div>

				<!-- Close button -->
				{#if onClose}
					<button type="button"
						onclick={handleClose}
						class="absolute top-4 right-4 p-2 text-white/70 hover:text-white hover:bg-white/10 rounded-lg hover:scale-110 active:scale-90 transition-all duration-200"
						aria-label="Close signup prompt"
					>
						<X class="w-5 h-5" />
					</button>
				{/if}
			</div>
		</div>
	{/if}
{/if}
