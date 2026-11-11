<script lang="ts">
	import { adaptiveLearningStore } from '$lib/stores/adaptiveLearningStore.svelte';
	import PerformanceTab from '../sections/PerformanceTab.svelte';
	import LearningTimeseriesChart from '$lib/components/admin/adaptive-learning/LearningTimeseriesChart.svelte';
</script>

<div class="flex flex-col gap-6">
	<section class="grid gap-4 md:grid-cols-2">
		<LearningTimeseriesChart metric="rule_success_rate" title="Rule success rate (last 30 days)" bucket="day" />
		<LearningTimeseriesChart metric="applications_volume" title="Application outcomes (last 30 days)" bucket="day" />
		<LearningTimeseriesChart metric="rules_created" title="Rules created per week (last 30 days)" bucket="week" />
		<LearningTimeseriesChart metric="rules_deactivated" title="Rules deactivated per week (last 30 days)" bucket="week" />
	</section>

	<PerformanceTab store={adaptiveLearningStore} />
</div>
