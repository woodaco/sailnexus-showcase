<script lang="ts">
	import { MarketIntelligenceDashboard } from '$lib/components/semantic';
	import { FeatureGate } from '$lib/components/subscription';
</script>

<svelte:head>
	<title>Market Intelligence — SailNexus</title>
</svelte:head>

<FeatureGate feature="ai" fallback="lock">
	<div class="container-wide py-6">
		<MarketIntelligenceDashboard autoLoad={true} />
	</div>
</FeatureGate>
