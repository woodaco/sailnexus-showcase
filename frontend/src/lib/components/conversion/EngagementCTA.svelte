<script lang="ts">
	import { onMount } from 'svelte';
	import { browser } from '$app/environment';
	import { goto } from '$app/navigation';
	import { fly } from 'svelte/transition';
	import { Heart, Bell, Eye, X, Clock, Ship, Sparkles } from '@lucide/svelte';
	import Button from '$lib/components/ui/Button.svelte';

	interface Props {
		boatId?: number;
		boatTitle?: string;
		hasPriceReduction?: boolean;
		viewedListingsCount?: number;
		timeOnPageSeconds?: number;
		scrollDepthPercent?: number;
		onSignupClick?: () => void;
		onDismiss?: () => void;
	}

	let {
		boatId,
		boatTitle,
		hasPriceReduction = false,
		viewedListingsCount = 0,
		timeOnPageSeconds = 0,
		scrollDepthPercent = 0,
		onSignupClick,
		onDismiss
	}: Props = $props();

	let showCTA = $state(false);
	let ctaType = $state<'time' | 'views' | 'price' | 'scroll' | 'interest'>('time');
	let dismissed = $state(false);
	let startTime = $state(0);
	let currentTime = $state(0);

	// Engagement thresholds
	const TIME_THRESHOLD = 30; // seconds
	const VIEWS_THRESHOLD = 5;
	const SCROLL_THRESHOLD = 50; // percent

	// Track time on page
	onMount(() => {
		if (!browser) return;

		startTime = Date.now();

		// Check if user has dismissed before (session storage)
		const dismissedKey = `engagement_cta_dismissed_${boatId || 'global'}`;
		if (sessionStorage.getItem(dismissedKey)) {
			dismissed = true;
			return;
		}

		const viewedKey = 'viewed_listings';
		const viewed = JSON.parse(sessionStorage.getItem(viewedKey) || '[]');
		if (boatId && !viewed.includes(boatId)) {
			viewed.push(boatId);
			sessionStorage.setItem(viewedKey, JSON.stringify(viewed));
		}
		const totalViewed = viewed.length;

		// Determine which CTA to show based on context
		if (hasPriceReduction) {
			ctaType = 'price';
			showCTA = true;
		} else if (totalViewed >= VIEWS_THRESHOLD) {
			ctaType = 'views';
			showCTA = true;
		}

		const timer = setInterval(() => {
			currentTime = Math.floor((Date.now() - startTime) / 1000);

			if (!showCTA && !dismissed && currentTime >= TIME_THRESHOLD) {
				ctaType = 'time';
				showCTA = true;
			}
		}, 1000);

		return () => {
			clearInterval(timer);
		};
	});

	const ctaContent = $derived({
		time: {
			icon: Clock,
			title: 'Interested in this boat?',
			description: 'Save it to your favorites and get notified of price changes.',
			cta: 'Create Free Account',
			gradient: 'from-ocean-500 to-aqua-500'
		},
		views: {
			icon: Eye,
			title: `You've viewed ${viewedListingsCount || 5} boats`,
			description: 'Create an account to save your searches and favorites.',
			cta: 'Save Your Progress',
			gradient: 'from-coral-500 to-coral-600'
		},
		price: {
			icon: Bell,
			title: 'Price just dropped!',
			description: 'Sign up to get notified when prices drop on boats you love.',
			cta: 'Get Price Alerts',
			gradient: 'from-seafoam-500 to-emerald-500'
		},
		scroll: {
			icon: Ship,
			title: 'Found what you\'re looking for?',
			description: 'Save this boat and compare it with others.',
			cta: 'Start Comparing',
			gradient: 'from-purple-500 to-indigo-500'
		},
		interest: {
			icon: Heart,
			title: 'Like this boat?',
			description: 'Save it to your favorites to track it over time.',
			cta: 'Save to Favorites',
			gradient: 'from-pink-500 to-rose-500'
		}
	}[ctaType]);

	function handleCta() {
		if (onSignupClick) {
			onSignupClick();
		} else {
			goto('/register');
		}
	}

	function handleDismiss() {
		dismissed = true;
		showCTA = false;

		// Remember dismissal in session
		if (browser) {
			const dismissedKey = `engagement_cta_dismissed_${boatId || 'global'}`;
			sessionStorage.setItem(dismissedKey, 'true');
		}

		if (onDismiss) {
			onDismiss();
		}
	}
</script>

{#if showCTA && !dismissed}
	<div
		class="fixed bottom-4 right-4 z-50 max-w-sm w-full mx-4"
		transition:fly={{ y: 100, duration: 300 }}
	>
		<div class="bg-card dark:bg-neutral-800 rounded-2xl shadow-2xl border border-border dark:border-neutral-700 overflow-hidden">
			<!-- Gradient header -->
			<div class="bg-gradient-to-r {ctaContent.gradient} p-4 text-white relative">
				<button type="button"
					onclick={handleDismiss}
					class="absolute top-2 right-2 p-1.5 hover:bg-white/20 rounded-lg transition-colors"
					aria-label="Dismiss"
				>
					<X class="w-4 h-4" />
				</button>

				<div class="flex items-center gap-3">
					<div class="w-12 h-12 bg-white/20 rounded-xl flex items-center justify-center backdrop-blur-sm">
						<ctaContent.icon class="w-6 h-6" />
					</div>
					<div>
						<h3 class="font-bold text-lg">{ctaContent.title}</h3>
						<p class="text-white/80 text-sm">{ctaContent.description}</p>
					</div>
				</div>
			</div>

			<!-- CTA buttons -->
			<div class="p-4 space-y-3">
				<Button
					onclick={handleCta}
					class="w-full bg-gradient-to-r {ctaContent.gradient} hover:opacity-90 text-white font-semibold py-3"
				>
					<Sparkles class="w-4 h-4 mr-2" />
					{ctaContent.cta}
				</Button>

				<div class="text-center">
					<span class="text-xs text-neutral-500">
						Already have an account?
						<button type="button" onclick={() => goto('/login')} class="text-ocean-600 hover:underline font-medium">
							Sign In
						</button>
					</span>
				</div>
			</div>
		</div>
	</div>
{/if}
