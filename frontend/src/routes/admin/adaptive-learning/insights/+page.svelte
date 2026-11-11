<script lang="ts">
  import { onMount } from 'svelte';
  import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
  import InsightsTab from '../sections/InsightsTab.svelte';

  onMount(() => {
    if (adaptiveLearningStore.insights.length === 0) {
      adaptiveLearningStore.generateLearningInsights();
    }
  });
</script>

<InsightsTab
  store={adaptiveLearningStore}
  onRefresh={() => adaptiveLearningStore.generateLearningInsights()}
/>
