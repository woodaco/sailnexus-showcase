<script lang="ts">
  import { onMount } from 'svelte';
  import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
  import RecommendationsTab from '../sections/RecommendationsTab.svelte';

  onMount(() => {
    if (adaptiveLearningStore.recommendations.length === 0) {
      adaptiveLearningStore.generateLearningRecommendations();
    }
  });
</script>

<RecommendationsTab
  store={adaptiveLearningStore}
  onRefresh={() => adaptiveLearningStore.generateLearningRecommendations()}
  onGenerate={() => adaptiveLearningStore.generateLearningRecommendations()}
/>
