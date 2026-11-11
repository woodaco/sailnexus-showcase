<script lang="ts">
    import * as store from '$lib/stores/extractionCaptureStore.svelte';
    import { getQualityColor, getQualityBgColor } from '$lib/types/extractionPipeline';

    let stats = $derived(store.getStats());
</script>

{#if stats}
    <div class="bg-white rounded-lg shadow p-6 mb-6">
        <h2 class="text-lg font-semibold mb-4">Extraction Statistics</h2>

        <!-- Summary cards -->
        <div class="grid grid-cols-2 md:grid-cols-4 gap-4 mb-6">
            <div class="bg-blue-50 rounded-lg p-4">
                <div class="text-2xl font-bold text-blue-700">{stats.totalCaptures}</div>
                <div class="text-sm text-blue-600">Total Captures</div>
            </div>
            <div class="bg-green-50 rounded-lg p-4">
                <div class="text-2xl font-bold text-green-700">{stats.successfulCaptures}</div>
                <div class="text-sm text-green-600">Successful</div>
            </div>
            <div class="bg-red-50 rounded-lg p-4">
                <div class="text-2xl font-bold text-red-700">{stats.failedCaptures}</div>
                <div class="text-sm text-red-600">Failed</div>
            </div>
            <div class="bg-purple-50 rounded-lg p-4">
                <div class="text-2xl font-bold text-purple-700">{stats.successRate.toFixed(1)}%</div>
                <div class="text-sm text-purple-600">Success Rate</div>
            </div>
        </div>

        <div class="grid grid-cols-1 md:grid-cols-2 gap-6">
            <!-- Quality distribution -->
            <div>
                <h3 class="text-sm font-semibold text-gray-700 mb-2">By Quality Level</h3>
                <div class="space-y-2">
                    {#each Object.entries(stats.capturesByQualityLevel) as [level, count]}
                        <div class="flex items-center justify-between">
                            <span class={`px-2 py-0.5 rounded text-sm ${getQualityBgColor(level)} ${getQualityColor(level)}`}>
                                {level}
                            </span>
                            <div class="flex items-center gap-2">
                                <div class="w-32 h-2 bg-gray-200 rounded-full overflow-hidden">
                                    <div
                                        class="h-full bg-blue-500"
                                        style="width: {stats.totalCaptures > 0 ? (count / stats.totalCaptures * 100) : 0}%"
                                    ></div>
                                </div>
                                <span class="text-sm text-gray-600 w-12 text-right">{count}</span>
                            </div>
                        </div>
                    {/each}
                </div>
            </div>

            <!-- Domain distribution -->
            <div>
                <h3 class="text-sm font-semibold text-gray-700 mb-2">By Domain</h3>
                <div class="space-y-2 max-h-40 overflow-y-auto">
                    {#each Object.entries(stats.capturesByDomain).sort((a, b) => b[1] - a[1]).slice(0, 10) as [domain, count]}
                        <div class="flex items-center justify-between">
                            <span class="text-sm text-gray-700 truncate flex-1">{domain}</span>
                            <div class="flex items-center gap-2">
                                <div class="w-24 h-2 bg-gray-200 rounded-full overflow-hidden">
                                    <div
                                        class="h-full bg-green-500"
                                        style="width: {stats.totalCaptures > 0 ? (count / stats.totalCaptures * 100) : 0}%"
                                    ></div>
                                </div>
                                <span class="text-sm text-gray-600 w-12 text-right">{count}</span>
                            </div>
                        </div>
                    {/each}
                </div>
            </div>

            <!-- Failure stages -->
            {#if Object.keys(stats.failuresByStage).length > 0}
                <div>
                    <h3 class="text-sm font-semibold text-gray-700 mb-2">Failures by Stage</h3>
                    <div class="space-y-2">
                        {#each Object.entries(stats.failuresByStage).sort((a, b) => b[1] - a[1]) as [stage, count]}
                            <div class="flex items-center justify-between">
                                <span class="text-sm text-gray-700">{stage}</span>
                                <span class="text-sm font-semibold text-red-600">{count}</span>
                            </div>
                        {/each}
                    </div>
                </div>
            {/if}

            <!-- Performance -->
            <div>
                <h3 class="text-sm font-semibold text-gray-700 mb-2">Performance</h3>
                <div class="space-y-2">
                    <div class="flex justify-between">
                        <span class="text-sm text-gray-600">Avg Duration</span>
                        <span class="text-sm font-semibold">
                            {stats.averageDurationMs < 1000
                                ? `${Math.round(stats.averageDurationMs)}ms`
                                : `${(stats.averageDurationMs / 1000).toFixed(1)}s`}
                        </span>
                    </div>
                    <div class="flex justify-between">
                        <span class="text-sm text-gray-600">Avg Quality Score</span>
                        <span class="text-sm font-semibold">{(stats.averageQualityScore * 100).toFixed(1)}%</span>
                    </div>
                </div>
            </div>
        </div>
    </div>
{:else}
    <div class="bg-gray-100 rounded-lg p-6 mb-6 text-center text-gray-500">
        Loading statistics...
    </div>
{/if}
