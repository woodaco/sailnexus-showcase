<script lang="ts">
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import RulesTab from '../sections/RulesTab.svelte';
</script>

<RulesTab
	store={adaptiveLearningStore}
	onRefresh={() => adaptiveLearningStore.loadRulePerformances()}
/>
