<script lang="ts">
	import { Heart, Anchor, Ruler, Ship, BarChart2, Eye } from '@lucide/svelte';
	import type { FavoriteBoatModelDto } from '$lib/types/boat';
	import { formatPrice } from '$lib/utils/boat';

	let {
		model,
		onView,
		onRemove
	}: {
		model: FavoriteBoatModelDto;
		onView: (model: FavoriteBoatModelDto) => void;
		onRemove: (model: FavoriteBoatModelDto) => void;
	} = $props();

	function formatLengthFt(lengthOverall: number | undefined): string {
		if (!lengthOverall || lengthOverall <= 0) return '—';
		return `${Math.round(lengthOverall)}′`;
	}
</script>

<a
	href={`/app/boats/${model.boatId}`}
	class="dash-model-card group/model"
	onclick={(e) => {
		e.preventDefault();
		onView(model);
	}}
	aria-label={`View ${model.make ?? ''} ${model.model ?? ''} details`}
>
	<div class="dash-model-card-image">
		{#if model.primaryImageUrl}
			<img
				src={model.primaryImageUrl}
				alt="{model.make ?? ''} {model.model ?? ''}"
				class="w-full h-full object-cover transition-transform duration-700 group-hover/model:scale-105"
			/>
		{:else}
			<div class="dash-model-card-image-fallback">
				<Anchor class="w-12 h-12 text-ocean-400" />
			</div>
		{/if}

		<span class="dash-model-card-type-chip">
			<Anchor class="w-3 h-3" />
			MODEL
		</span>

		<button
			type="button"
			class="dash-model-card-remove"
			onclick={(e) => {
				e.preventDefault();
				e.stopPropagation();
				onRemove(model);
			}}
			aria-label="Remove from favorites"
			title="Remove from favorites"
		>
			<Heart class="w-4 h-4 fill-current" />
		</button>
	</div>

	<div class="dash-model-card-body">
		<h4 class="dash-model-card-title">
			{model.make ?? ''}
			{model.model ?? ''}
		</h4>
		{#if model.designer}
			<p class="dash-model-card-subtitle">by {model.designer}</p>
		{:else if model.yearIntroduced}
			<p class="dash-model-card-subtitle">
				Introduced {model.yearIntroduced}{#if model.yearDiscontinued}–{model.yearDiscontinued}{/if}
			</p>
		{/if}

		<div class="dash-model-card-specs">
			<span class="dash-model-card-spec" title="Length overall">
				<Ruler class="w-3 h-3" />
				{formatLengthFt(model.lengthOverall)}
			</span>
			{#if model.rigType}
				<span class="dash-model-card-spec" title="Rig type">
					<Ship class="w-3 h-3" />
					{model.rigType}
				</span>
			{/if}
		</div>

		<div class="dash-model-card-activity">
			<div class="dash-model-card-activity-row">
				<BarChart2 class="w-3.5 h-3.5 text-ocean-500" />
				<span>
					<b>{model.listingCount}</b>
					active listing{model.listingCount === 1 ? '' : 's'}
				</span>
			</div>
			{#if model.averageListingPrice}
				<div class="dash-model-card-activity-price">
					avg {formatPrice(model.averageListingPrice)}
				</div>
			{/if}
		</div>

		<div class="dash-model-card-footer">
			<Eye class="w-3.5 h-3.5" />
			View model details
		</div>
	</div>
</a>

<style>
	.dash-model-card {
		display: flex;
		flex-direction: column;
		width: 100%;
		padding: 0;
		background: hsl(var(--card));
		border: 1px solid hsl(var(--border));
		border-radius: 1rem;
		overflow: hidden;
		cursor: pointer;
		box-shadow: 0 1px 3px rgba(15, 23, 42, 0.05);
		transition: transform 0.3s ease, box-shadow 0.3s ease, border-color 0.3s ease;
		text-decoration: none;
		color: inherit;
		text-align: left;
	}

	.dash-model-card:focus-visible {
		outline: 2px solid hsl(var(--primary));
		outline-offset: 2px;
	}

	:global(.dark) .dash-model-card {
		background: rgba(23, 23, 23, 0.6);
		border-color: rgba(255, 255, 255, 0.08);
	}

	.dash-model-card:hover {
		transform: translateY(-4px);
		border-color: rgba(14, 165, 233, 0.4);
		box-shadow: 0 12px 28px -8px rgba(14, 165, 233, 0.25);
	}

	:global(.dark) .dash-model-card:hover {
		border-color: rgba(14, 165, 233, 0.5);
		box-shadow: 0 14px 32px -10px rgba(14, 165, 233, 0.35);
	}

	.dash-model-card-image {
		position: relative;
		width: 100%;
		aspect-ratio: 16 / 10;
		overflow: hidden;
		background: linear-gradient(135deg, #0c4a6e 0%, #0e7490 100%);
	}

	.dash-model-card-image-fallback {
		width: 100%;
		height: 100%;
		display: flex;
		align-items: center;
		justify-content: center;
		background: linear-gradient(135deg, rgba(14, 165, 233, 0.15), rgba(6, 182, 212, 0.15));
	}

	.dash-model-card-type-chip {
		position: absolute;
		top: 0.625rem;
		left: 0.625rem;
		display: inline-flex;
		align-items: center;
		gap: 0.3rem;
		padding: 0.3rem 0.5rem;
		border-radius: 9999px;
		background: linear-gradient(135deg, #38bdf8 0%, #0ea5e9 100%);
		color: #fff;
		font-size: 0.625rem;
		font-weight: 800;
		letter-spacing: 0.08em;
		box-shadow: 0 2px 8px rgba(14, 165, 233, 0.4);
		text-shadow: 0 1px 2px rgba(0, 0, 0, 0.2);
	}

	.dash-model-card-remove {
		position: absolute;
		top: 0.625rem;
		right: 0.625rem;
		width: 2rem;
		height: 2rem;
		display: flex;
		align-items: center;
		justify-content: center;
		border-radius: 9999px;
		background: rgba(255, 255, 255, 0.95);
		color: #e11d48;
		border: 0;
		cursor: pointer;
		box-shadow: 0 2px 8px rgba(0, 0, 0, 0.18);
		transition: transform 0.2s ease, background 0.2s ease;
	}

	.dash-model-card-remove:hover {
		transform: scale(1.1);
		background: #fff;
		color: #be123c;
	}

	.dash-model-card-body {
		display: flex;
		flex-direction: column;
		gap: 0.5rem;
		padding: 0.875rem 1rem 1rem 1rem;
	}

	.dash-model-card-title {
		font-size: 1rem;
		font-weight: 700;
		color: hsl(var(--foreground));
		line-height: 1.3;
		overflow: hidden;
		text-overflow: ellipsis;
		display: -webkit-box;
		-webkit-line-clamp: 1;
		line-clamp: 1;
		-webkit-box-orient: vertical;
	}

	.dash-model-card-subtitle {
		font-size: 0.75rem;
		color: hsl(var(--muted-foreground));
		line-height: 1.3;
		overflow: hidden;
		text-overflow: ellipsis;
		white-space: nowrap;
	}

	.dash-model-card-specs {
		display: flex;
		align-items: center;
		flex-wrap: wrap;
		gap: 0.375rem;
		margin-top: 0.125rem;
	}

	.dash-model-card-spec {
		display: inline-flex;
		align-items: center;
		gap: 0.25rem;
		padding: 0.25rem 0.45rem;
		border-radius: 9999px;
		background: rgba(14, 165, 233, 0.08);
		color: hsl(var(--foreground));
		font-size: 0.6875rem;
		font-weight: 600;
	}

	:global(.dark) .dash-model-card-spec {
		background: rgba(14, 165, 233, 0.12);
	}

	.dash-model-card-activity {
		display: flex;
		align-items: center;
		justify-content: space-between;
		gap: 0.5rem;
		padding: 0.5rem 0.625rem;
		background: rgba(15, 23, 42, 0.04);
		border-radius: 0.5rem;
		margin-top: 0.25rem;
	}

	:global(.dark) .dash-model-card-activity {
		background: rgba(255, 255, 255, 0.04);
	}

	.dash-model-card-activity-row {
		display: flex;
		align-items: center;
		gap: 0.35rem;
		font-size: 0.75rem;
		color: hsl(var(--foreground));
	}

	.dash-model-card-activity-row b {
		font-variant-numeric: tabular-nums;
		color: hsl(var(--primary));
	}

	.dash-model-card-activity-price {
		font-size: 0.6875rem;
		font-weight: 600;
		color: hsl(var(--muted-foreground));
		font-variant-numeric: tabular-nums;
	}

	.dash-model-card-footer {
		display: flex;
		align-items: center;
		gap: 0.35rem;
		padding-top: 0.5rem;
		margin-top: 0.125rem;
		border-top: 1px solid hsl(var(--border));
		font-size: 0.75rem;
		font-weight: 600;
		color: hsl(var(--primary));
		opacity: 0.8;
		transition: opacity 0.2s ease, transform 0.2s ease;
	}

	.dash-model-card:hover .dash-model-card-footer {
		opacity: 1;
		transform: translateX(2px);
	}
</style>
