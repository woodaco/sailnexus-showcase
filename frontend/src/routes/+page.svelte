<script lang="ts">
	import { goto } from '$app/navigation';
	import { authStore } from '$lib/stores/authStore.svelte';
	import {
		Anchor,
		Search,
		BarChart3,
		Globe,
		Star,
		ArrowRight,
		CheckCircle
	} from '@lucide/svelte';
	import Button from '$lib/components/ui/button/button.svelte';
	import SeoHead from '$lib/components/common/SeoHead.svelte';
	import { pageEntrance } from '$lib/actions/pageEntrance';

	// If user is already authenticated, redirect to app (client-side only)
	import { browser } from '$app/environment';
	
	$effect(() => {
		if (browser && authStore.isAuthenticated) {
			goto('/app');
		}
	});

	const features = [
		{
			icon: Search,
			title: 'Intelligent Search',
			description: 'Find boats using AI-powered search with filters for make, model, price, location, and more.'
		},

		{
			icon: Globe,
			title: 'Global Marketplace',
			description: 'Access listings from around the world with interactive map visualization and location-based search.'
		},
		{
			icon: BarChart3,
			title: 'Market Analytics',
			description: 'Get AI-powered market insights, price trends, and deal scoring to make informed decisions.'
		},
		{
			icon: Star,
			title: 'Blue Water Ratings',
			description: 'Comprehensive seaworthiness analysis and blue water sailing capability assessments.'
		}
	];

	const benefits = [
		'Save time with intelligent search filters',
		'Access global boat listings in one place',
		'Get AI-powered market insights and deal analysis',
		'Compare boats side-by-side with detailed analytics',
		'Track price changes and market trends',
		'Expert blue water sailing assessments'
	];
</script>

<SeoHead
	title="Find Your Perfect Sailboat — SailNexus"
	description="The world's most intelligent sailboat marketplace. Find, compare, and analyze sailboats with AI-powered insights."
	canonicalPath="/"
/>

<div use:pageEntrance>
<!-- Navigation -->
<nav class="sticky top-0 z-50 w-full border-b border-border/40 bg-background/95 backdrop-blur supports-[backdrop-filter]:bg-background/60">
	<div class="container-wide">
		<div class="flex justify-between items-center py-4">
			<div class="flex items-center space-x-2">
				<Anchor class="w-8 h-8 text-ocean-600 dark:text-ocean-400" />
				<span class="text-xl font-bold text-neutral-900 dark:text-white maritime-font">SailNexus</span>
			</div>
			
			<div class="flex items-center space-x-4">
				<Button href="/login" variant="link" class="text-neutral-600 dark:text-neutral-300 hover:text-ocean-600 dark:hover:text-ocean-400 transition-colors duration-200">
					Sign In
				</Button>
				<Button href="/register" class="active:scale-[0.97] transition-transform duration-150">
					Get Started
				</Button>
			</div>
		</div>
	</div>
</nav>

<!-- Hero Section -->
<section class="relative py-20 lg:py-32 overflow-hidden bg-card dark:bg-neutral-900">
	<!-- Background Pattern -->
	<div class="absolute inset-0 bg-wave-pattern opacity-30"></div>
	
	<div class="relative container-wide">
		<div class="text-center">
			<h1 class="text-4xl md:text-6xl lg:text-7xl font-bold text-neutral-900 dark:text-white maritime-font mb-6">
				Find Your Perfect
				<span class="text-ocean-600 dark:text-ocean-400">Sailboat</span>
			</h1>
			
			<p class="text-xl md:text-2xl text-neutral-600 dark:text-neutral-300 mb-8 max-w-3xl mx-auto">
				The world's most intelligent sailboat marketplace with AI-powered search, 
				market analytics, and comprehensive boat analysis.
			</p>
			
			<div class="flex flex-col sm:flex-row gap-4 justify-center items-center">
				<Button href="/register" size="lg" class="flex items-center gap-2 active:scale-[0.97] transition-transform duration-150">
					Start Searching
					<ArrowRight class="w-4 h-4" />
				</Button>

				<Button href="/boats" variant="outline" size="lg" class="active:scale-[0.97] transition-transform duration-150">
					Browse Boats
				</Button>

				<Button href="/pricing" variant="outline" size="lg" class="active:scale-[0.97] transition-transform duration-150">
					View Pricing
				</Button>
			</div>
		</div>
		
		<!-- Hero visual with animated anchor -->
		<div class="mt-16 relative w-full max-w-4xl mx-auto h-64 sm:h-80 lg:h-96 bg-gradient-to-br from-ocean-200/20 to-aqua-200/20 rounded-xl shadow-xl flex items-center justify-center overflow-hidden">
			<div class="absolute inset-0 bg-topography opacity-10"></div>
			<Anchor class="w-24 h-24 text-ocean-400 animate-float" />
		</div>
	</div>
</section>

<!-- Features Section -->
<section class="py-20 bg-gray-100 dark:bg-neutral-900">
	<div class="container-wide">
		<div class="text-center mb-16">
			<h2 class="text-3xl md:text-4xl font-bold text-neutral-900 dark:text-white maritime-font mb-4">
				Why SailNexus?
			</h2>
			<p class="text-xl text-neutral-600 dark:text-neutral-300 max-w-2xl mx-auto">
				Advanced technology meets maritime expertise to give you the ultimate boat buying experience.
			</p>
		</div>
		
		<div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-8">
			{#each features as feature}
				{@const IconComponent = feature.icon}
				<div class="group text-center p-6 rounded-lg hover:bg-neutral-50 dark:hover:bg-neutral-800 hover:shadow-xl hover:-translate-y-2 transition-all duration-300">
					<div class="w-16 h-16 bg-ocean-100 dark:bg-ocean-900 rounded-lg flex items-center justify-center mx-auto mb-4">
						<IconComponent class="w-8 h-8 text-ocean-600 dark:text-ocean-400 group-hover:scale-110 group-hover:rotate-3 transition-all duration-300" />
					</div>
					<h3 class="text-xl font-semibold text-neutral-900 dark:text-white mb-2">{feature.title}</h3>
					<p class="text-neutral-600 dark:text-neutral-400">{feature.description}</p>
				</div>
			{/each}
		</div>
	</div>
</section>

<!-- Benefits Section -->
<section class="py-20 bg-ocean-50 dark:bg-ocean-950">
	<div class="container-wide">
		<div class="grid grid-cols-1 lg:grid-cols-2 gap-12 items-center">
			<div>
				<h2 class="text-3xl md:text-4xl font-bold text-neutral-900 dark:text-white maritime-font mb-6">
					Everything You Need to Find the Perfect Boat
				</h2>
				<p class="text-lg text-neutral-600 dark:text-neutral-300 mb-8">
					Our platform combines cutting-edge AI technology with deep maritime expertise 
					to help you make the best boat buying decisions.
				</p>
				
				<div class="space-y-4">
					{#each benefits as benefit}
						<div class="flex items-start space-x-3">
							<CheckCircle class="w-6 h-6 text-seafoam-500 flex-shrink-0 mt-0.5" />
							<span class="text-neutral-700 dark:text-neutral-300">{benefit}</span>
						</div>
					{/each}
				</div>
			</div>
			
			<div class="bg-gray-100 dark:bg-neutral-900 rounded-lg shadow-xl p-8 border border-cyan-500/30 hover:shadow-2xl hover:-translate-y-2 hover:scale-[1.02] transition-all duration-300">
				<h3 class="text-2xl font-bold text-neutral-900 dark:text-white mb-6">Ready to Get Started?</h3>
				<p class="text-neutral-600 dark:text-neutral-300 mb-6">
					Join thousands of sailors who trust SailNexus to find their perfect vessel.
				</p>
				
				<div class="space-y-4">
					<Button href="/register" class="w-full bg-ocean-600 hover:bg-ocean-700 text-white font-semibold shadow-md active:scale-[0.97] transition-transform duration-150">
						Create Free Account
					</Button>
					<Button href="/login" variant="outline" class="w-full active:scale-[0.97] transition-transform duration-150">
						Sign In
					</Button>
				</div>
			</div>
		</div>
	</div>
</section>

<!-- CTA Section -->
<section class="py-20 bg-ocean-600 dark:bg-ocean-800 text-white">
	<div class="max-w-4xl mx-auto text-center px-4 sm:px-6 lg:px-8">
		<h2 class="text-3xl md:text-4xl font-bold maritime-font mb-4">
			Start Your Journey Today
		</h2>
		<p class="text-xl text-ocean-100 mb-8">
			Find your dream sailboat with the world's most advanced boat marketplace.
		</p>
		<Button href="/register" variant="outline" size="lg" class="flex items-center gap-2 text-white border-white hover:bg-white hover:text-ocean-600 active:scale-[0.97] transition-transform duration-150">
				Get Started Free
				<ArrowRight class="w-4 h-4" />
		</Button>
	</div>
</section>
</div>
