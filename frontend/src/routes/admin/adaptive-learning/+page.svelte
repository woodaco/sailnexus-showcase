<script lang="ts">
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import DashboardTab from './sections/DashboardTab.svelte';
</script>

<DashboardTab store={adaptiveLearningStore} />
