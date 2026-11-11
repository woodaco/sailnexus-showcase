<script lang="ts">
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import EventsTab from '../sections/EventsTab.svelte';

	let eventTypeFilter = $state('');
	let impactFilter = $state('');

	let filteredEvents = $derived.by(() => {
		let events = adaptiveLearningStore.learningEvents;
		if (eventTypeFilter) events = events.filter((e) => e.eventType === eventTypeFilter);
		if (impactFilter) events = events.filter((e) => e.impact === impactFilter);
		return events;
	});
</script>

<EventsTab
	events={filteredEvents}
	{eventTypeFilter}
	{impactFilter}
	onEventTypeFilterChange={(v) => (eventTypeFilter = v)}
	onImpactFilterChange={(v) => (impactFilter = v)}
/>
