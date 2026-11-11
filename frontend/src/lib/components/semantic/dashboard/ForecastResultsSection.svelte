<script lang="ts">
	import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
	import Badge from '$lib/components/ui/badge/badge.svelte';
	import { LineChart, AlertTriangle } from '@lucide/svelte';
	import { semanticStore } from '$lib/stores/semanticStore.svelte';
	import { formatPrice } from './marketHelpers';
</script>

<Card>
	<CardHeader>
		<CardTitle class="flex items-center gap-2">
			<LineChart class="h-5 w-5 text-indigo-600" />
			Market Price Forecast
			<Badge variant="secondary">{semanticStore.marketForecasts.length} segments</Badge>
		</CardTitle>
	</CardHeader>
	<CardContent class="space-y-6">
		{#each semanticStore.marketForecasts as forecast}
			<div class="border rounded-lg p-4 space-y-4">
				<div class="flex items-center justify-between">
					<h4 class="font-semibold capitalize">{forecast.marketCategory.replace(/_/g, ' ')}</h4>
					<div class="flex items-center gap-2">
						<Badge variant="outline">{forecast.forecastType}</Badge>
						<Badge variant={forecast.confidenceScore > 0.7 ? 'default' : forecast.confidenceScore > 0.4 ? 'secondary' : 'destructive'}>
							{(forecast.confidenceScore * 100).toFixed(0)}% confidence
						</Badge>
					</div>
				</div>

				{#if forecast.predictedPrice != null || (forecast as { priceForecast?: { currentAveragePrice: number; forecastAveragePrice: number; expectedChangePercentage: number; priceVolatility: number; forecastPoints?: Array<{ forecastPrice: number; upperBound?: number; lowerBound?: number; date?: string; confidence?: number }> } }).priceForecast}
					{@const pf = (forecast as { priceForecast?: { currentAveragePrice: number; forecastAveragePrice: number; expectedChangePercentage: number; priceVolatility: number; forecastPoints?: Array<{ forecastPrice: number; upperBound?: number; lowerBound?: number; date?: string; confidence?: number }> } }).priceForecast}
					{#if pf}
						<div class="grid grid-cols-2 md:grid-cols-4 gap-3">
							<div class="p-3 bg-muted rounded-lg">
								<p class="text-xs text-muted-foreground">Current Avg</p>
								<p class="font-bold">{formatPrice(pf.currentAveragePrice)}</p>
							</div>
							<div class="p-3 bg-muted rounded-lg">
								<p class="text-xs text-muted-foreground">Forecast Avg</p>
								<p class="font-bold {pf.forecastAveragePrice > pf.currentAveragePrice ? 'text-green-600' : pf.forecastAveragePrice < pf.currentAveragePrice ? 'text-red-600' : ''}">{formatPrice(pf.forecastAveragePrice)}</p>
							</div>
							<div class="p-3 bg-muted rounded-lg">
								<p class="text-xs text-muted-foreground">Expected Change</p>
								<p class="font-bold {pf.expectedChangePercentage > 0 ? 'text-green-600' : pf.expectedChangePercentage < 0 ? 'text-red-600' : ''}">
									{pf.expectedChangePercentage > 0 ? '+' : ''}{pf.expectedChangePercentage?.toFixed(1)}%
								</p>
							</div>
							<div class="p-3 bg-muted rounded-lg">
								<p class="text-xs text-muted-foreground">Volatility</p>
								<p class="font-bold">{(pf.priceVolatility * 100)?.toFixed(1)}%</p>
							</div>
						</div>

						{#if pf.forecastPoints && pf.forecastPoints.length > 0}
							{@const points = pf.forecastPoints}
							{@const maxPrice = Math.max(...points.map((p) => p.upperBound || p.forecastPrice))}
							{@const minPrice = Math.min(...points.map((p) => p.lowerBound || p.forecastPrice))}
							{@const priceRange = maxPrice - minPrice || 1}
							<div class="space-y-2">
								<p class="text-sm font-medium">Price Projection Timeline</p>
								<div class="relative h-48 border rounded-lg p-4 bg-muted/30">
									<div class="flex items-end justify-between h-full gap-1">
										{#each points as point}
											{@const height = ((point.forecastPrice - minPrice) / priceRange) * 100}
											{@const upperHeight = (((point.upperBound || point.forecastPrice) - minPrice) / priceRange) * 100}
											{@const lowerHeight = (((point.lowerBound || point.forecastPrice) - minPrice) / priceRange) * 100}
											<div class="flex-1 flex flex-col items-center justify-end h-full relative group">
												<div
													class="absolute w-full bg-indigo-100 dark:bg-indigo-900/30 rounded-sm"
													style="bottom: {lowerHeight}%; height: {upperHeight - lowerHeight}%;"
												></div>
												<div
													class="relative w-3/4 bg-indigo-500 rounded-t-sm z-10 transition-all duration-300 hover:bg-indigo-600"
													style="height: {Math.max(2, height)}%;"
												></div>
												<div class="absolute bottom-full mb-1 hidden group-hover:block z-20 bg-popover text-popover-foreground text-xs p-2 rounded shadow-lg whitespace-nowrap">
													<p class="font-medium">{formatPrice(point.forecastPrice)}</p>
													<p>Range: {formatPrice(point.lowerBound)} - {formatPrice(point.upperBound)}</p>
													<p>Confidence: {((point.confidence ?? 0) * 100).toFixed(0)}%</p>
												</div>
											</div>
										{/each}
									</div>
									<div class="flex justify-between mt-1">
										<span class="text-[10px] text-muted-foreground">Week 1</span>
										<span class="text-[10px] text-muted-foreground">Week {points.length}</span>
									</div>
								</div>
								<div class="flex items-center gap-4 text-xs text-muted-foreground">
									<div class="flex items-center gap-1">
										<div class="w-3 h-3 bg-indigo-500 rounded-sm"></div>
										Forecast Price
									</div>
									<div class="flex items-center gap-1">
										<div class="w-3 h-3 bg-indigo-100 dark:bg-indigo-900/30 rounded-sm"></div>
										Confidence Band
									</div>
								</div>
							</div>
						{/if}
					{/if}
				{/if}

				{#if forecast.risks && forecast.risks.length > 0}
					<div class="space-y-1">
						<p class="text-sm font-medium flex items-center gap-1">
							<AlertTriangle class="h-3.5 w-3.5 text-amber-500" />
							Risk Factors
						</p>
						{#each forecast.risks as risk}
							<div class="text-sm text-muted-foreground pl-5">{risk}</div>
						{/each}
					</div>
				{/if}
			</div>
		{/each}
	</CardContent>
</Card>
