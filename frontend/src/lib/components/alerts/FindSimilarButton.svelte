<script lang="ts">
	import { Sparkles } from '@lucide/svelte';
	import FindSimilarDrawer from './FindSimilarDrawer.svelte';
	import type { BoatListing } from '$lib/types/boat';

	interface Props {
		boatId: number;
		boatTitle: string;
		isPro?: boolean;
		/**
		 * Whether the user already has an active SimilarToBoat alert for this
		 * boat. Used to reflect state in the drawer footer — the button itself
		 * always opens the drawer now, regardless of subscription state.
		 */
		isActive?: boolean;
		existingAlertId?: number | null;
		/** Pre-loaded similar boats — passed through to the drawer to avoid a duplicate fetch */
		initialSimilarBoats?: BoatListing[] | null;
		/**
		 * Notified when the user toggles the background alert inside the
		 * drawer. Parent should update its local `isActive` / `existingAlertId`
		 * state so re-opening the drawer reflects the new subscription state.
		 */
		onToggle?: (active: boolean, alertId: number | null) => void;
	}

	let { boatId, boatTitle, isPro = false, isActive = false, existingAlertId = null, initialSimilarBoats = null, onToggle }: Props = $props();

	let drawerOpen = $state(false);

	function openDrawer() {
		drawerOpen = true;
	}

	function handleAlertChange(active: boolean, alertId: number | null) {
		// Bubble the change up so the parent's derived state (the "Tracking"
		// visual hint in the button label below) stays in sync.
		onToggle?.(active, alertId);
	}
</script>

<button
	type="button"
	onclick={openDrawer}
	class="btn btn-sm active:scale-[0.97] transition-all duration-150
		{isActive
			? 'bg-purple-600 hover:bg-purple-700 text-white border-purple-600 dark:bg-purple-500 dark:hover:bg-purple-600 dark:border-purple-500'
			: 'btn-outline text-purple-700 border-purple-300 hover:bg-purple-50 dark:text-purple-300 dark:border-purple-700 dark:hover:bg-purple-950'}"
	data-testid="find-similar-btn"
	aria-label={isActive ? 'View similar boats (tracking enabled)' : 'View similar boats'}
	title={isActive ? 'View similar boats — tracking is enabled' : 'View boats similar to this one'}
>
	<div class="flex items-center justify-center space-x-2">
		<Sparkles class="w-4 h-4" />
		<span>{isActive ? 'View Similar' : 'Find Similar'}</span>
	</div>
</button>

<!--
	Drawer is rendered in the same component so a single boat card / detail
	page gets both the button and the immediate-results UX without the parent
	needing to manage drawer state. `bind:open` keeps the open/close in lockstep
	with the button's local state. When the user enables/disables the background
	subscription inside the drawer, onAlertChange bubbles the change up so
	callers can keep their isActive / existingAlertId props in sync.
-->
<FindSimilarDrawer
	bind:open={drawerOpen}
	{boatId}
	{boatTitle}
	{isPro}
	{existingAlertId}
	initialData={initialSimilarBoats}
	onAlertChange={handleAlertChange}
/>
