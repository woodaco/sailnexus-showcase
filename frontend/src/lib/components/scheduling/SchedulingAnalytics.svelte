<script lang="ts">
    import { schedulingStore } from '$lib/stores/schedulingStore.svelte';
    import { TrendingUp, TrendingDown, Activity, Clock, Gauge, Cpu, CheckCircle, RefreshCw, Download } from '@lucide/svelte';
    import { Button } from '$lib/components/ui/button';
    import { Card, CardContent, CardHeader, CardTitle } from '$lib/components/ui/card';
    import { Badge } from '$lib/components/ui/badge';
    import * as Select from '$lib/components/ui/select';
    import { Progress } from '$lib/components/ui/progress';
    import { format } from 'date-fns';
    import {
        safeNumber,
        getHealthScore,
        getHealthColor,
        healthStatusToString,
        formatDuration,
        type DistributionData
    } from './analytics/analyticsHelpers';
    import PerformancePanel from './analytics/PerformancePanel.svelte';
    import EfficiencyPanel from './analytics/EfficiencyPanel.svelte';
    import ResourcesPanel from './analytics/ResourcesPanel.svelte';
    import TrendsPanel from './analytics/TrendsPanel.svelte';

    let selectedTimeframe = $state<'1h' | '24h' | '7d' | '30d' | '90d'>('24h');
    let selectedMetric = $state<'performance' | 'efficiency' | 'resources' | 'trends'>('performance');
    let refreshing = $state(false);

    let analytics = $derived(schedulingStore.analytics);
    let dashboardData = $derived(schedulingStore.dashboardData);

    let performanceMetrics = $derived.by(() => {
        if (!analytics) return null;
        return {
            successRate: safeNumber(analytics.overallSuccessRate, 0) * 100,
            averageExecutionTime: safeNumber(analytics.averageExecutionTimeMinutes, 0),
            conflictResolutionRate: safeNumber(analytics.conflictResolutionRate, 0) * 100,
            resourceUtilization: safeNumber(analytics.resourceUtilization, 0) * 100,
            systemHealth: getHealthScore(healthStatusToString(analytics.overallHealthStatus))
        };
    });

    let distributionData = $derived.by<DistributionData | null>(() => {
        if (!analytics) return null;
        try {
            return {
                hourly: analytics.hourlyDistribution ? JSON.parse(analytics.hourlyDistribution) : {},
                priority: analytics.priorityDistribution ? JSON.parse(analytics.priorityDistribution) : {},
                scraper: analytics.scraperPerformance ? JSON.parse(analytics.scraperPerformance) : {}
            };
        } catch {
            return { hourly: {}, priority: {}, scraper: {} };
        }
    });

    async function refreshAnalytics() {
        refreshing = true;
        try {
            await schedulingStore.loadAnalytics();
            await schedulingStore.loadDashboard();
        } finally {
            refreshing = false;
        }
    }

    function exportAnalytics() {
        if (!analytics) return;
        const data = {
            generatedAt: new Date().toISOString(),
            timeframe: selectedTimeframe,
            analytics: analytics,
            dashboard: dashboardData
        };
        const blob = new Blob([JSON.stringify(data, null, 2)], { type: 'application/json' });
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = `scheduling-analytics-${format(new Date(), 'yyyy-MM-dd-HH-mm')}.json`;
        document.body.appendChild(a);
        a.click();
        document.body.removeChild(a);
        URL.revokeObjectURL(url);
    }
</script>

<div class="space-y-6">
    <Card class="bg-gradient-to-r from-slate-800 to-slate-700 border border-purple-500/30">
        <CardContent class="p-4">
            <div class="flex items-center justify-between">
                <div class="flex items-center space-x-4">
                    <div class="flex items-center space-x-2">
                        <Select.Root type="single" value={selectedTimeframe} onValueChange={(v: string | undefined) => selectedTimeframe = (v as typeof selectedTimeframe) || '24h'}>
                            <Select.Trigger class="w-32 bg-gray-100 dark:bg-slate-700 border-purple-600/30">
                                <Select.Value />
                            </Select.Trigger>
                            <Select.Content class="bg-white dark:bg-slate-800 border-purple-500/30">
                                <Select.Item value="1h">Last Hour</Select.Item>
                                <Select.Item value="24h">Last 24 Hours</Select.Item>
                                <Select.Item value="7d">Last 7 Days</Select.Item>
                                <Select.Item value="30d">Last 30 Days</Select.Item>
                                <Select.Item value="90d">Last 90 Days</Select.Item>
                            </Select.Content>
                        </Select.Root>

                        <Select.Root type="single" value={selectedMetric} onValueChange={(v: string | undefined) => selectedMetric = (v as typeof selectedMetric) || 'performance'}>
                            <Select.Trigger class="w-40 bg-gray-100 dark:bg-slate-700 border-cyan-600/30">
                                <Select.Value />
                            </Select.Trigger>
                            <Select.Content class="bg-white dark:bg-slate-800 border-cyan-500/30">
                                <Select.Item value="performance">Performance</Select.Item>
                                <Select.Item value="efficiency">Efficiency</Select.Item>
                                <Select.Item value="resources">Resources</Select.Item>
                                <Select.Item value="trends">Trends</Select.Item>
                            </Select.Content>
                        </Select.Root>
                    </div>

                    {#if analytics}
                        <div class="text-sm text-slate-300 font-mono">
                            Last updated: {analytics.createdAt ? format(new Date(analytics.createdAt), 'HH:mm:ss') : 'N/A'}
                        </div>
                    {/if}
                </div>

                <div class="flex items-center space-x-2">
                    <Button size="sm" variant="outline" onclick={refreshAnalytics} disabled={refreshing} class="border-cyan-400/30">
                        <RefreshCw class="w-4 h-4 mr-2 {refreshing ? 'animate-spin' : ''}" />
                        Refresh
                    </Button>
                    <Button size="sm" variant="outline" onclick={exportAnalytics} class="border-purple-400/30">
                        <Download class="w-4 h-4 mr-2" />
                        Export
                    </Button>
                </div>
            </div>
        </CardContent>
    </Card>

    <!-- KPIs -->
    <div class="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-4 gap-4">
        <Card class="bg-gradient-to-br from-slate-800/80 to-emerald-900/80 border-emerald-500/30">
            <CardContent class="p-4">
                <div class="flex items-center justify-between">
                    <div class="flex items-center space-x-3">
                        <div class="p-2 bg-gradient-to-br from-emerald-600 to-emerald-700 rounded-lg">
                            <CheckCircle class="w-5 h-5 text-white" />
                        </div>
                        <div>
                            <p class="text-2xl font-bold text-white">
                                {performanceMetrics ? `${performanceMetrics.successRate.toFixed(1)}%` : '0%'}
                            </p>
                            <p class="text-sm text-emerald-300 font-mono">Success Rate</p>
                        </div>
                    </div>
                    <div class="text-right">
                        <TrendingUp class="w-4 h-4 text-green-400" />
                    </div>
                </div>
                {#if performanceMetrics}
                    <Progress value={performanceMetrics.successRate} class="mt-3 h-2" />
                {/if}
            </CardContent>
        </Card>

        <Card class="bg-gradient-to-br from-slate-800/80 to-blue-900/80 border-blue-500/30">
            <CardContent class="p-4">
                <div class="flex items-center justify-between">
                    <div class="flex items-center space-x-3">
                        <div class="p-2 bg-gradient-to-br from-blue-600 to-blue-700 rounded-lg">
                            <Clock class="w-5 h-5 text-white" />
                        </div>
                        <div>
                            <p class="text-2xl font-bold text-white">
                                {performanceMetrics ? formatDuration(performanceMetrics.averageExecutionTime) : '0m'}
                            </p>
                            <p class="text-sm text-blue-300 font-mono">Avg Execution</p>
                        </div>
                    </div>
                    <div class="text-right">
                        <TrendingDown class="w-4 h-4 text-green-400" />
                    </div>
                </div>
            </CardContent>
        </Card>

        <Card class="bg-gradient-to-br from-slate-800/80 to-purple-900/80 border-purple-500/30">
            <CardContent class="p-4">
                <div class="flex items-center justify-between">
                    <div class="flex items-center space-x-3">
                        <div class="p-2 bg-gradient-to-br from-purple-600 to-purple-700 rounded-lg">
                            <Cpu class="w-5 h-5 text-white" />
                        </div>
                        <div>
                            <p class="text-2xl font-bold text-white">
                                {performanceMetrics ? `${performanceMetrics.resourceUtilization.toFixed(1)}%` : '0%'}
                            </p>
                            <p class="text-sm text-purple-300 font-mono">Resource Usage</p>
                        </div>
                    </div>
                    <div class="text-right">
                        <TrendingUp class="w-4 h-4 text-orange-400" />
                    </div>
                </div>
                {#if performanceMetrics}
                    <Progress value={performanceMetrics.resourceUtilization} class="mt-3 h-2" />
                {/if}
            </CardContent>
        </Card>

        <Card class="bg-gradient-to-br from-slate-800/80 to-cyan-900/80 border-cyan-500/30">
            <CardContent class="p-4">
                <div class="flex items-center justify-between">
                    <div class="flex items-center space-x-3">
                        <div class="p-2 bg-gradient-to-br from-cyan-600 to-cyan-700 rounded-lg">
                            <Gauge class="w-5 h-5 text-white" />
                        </div>
                        <div>
                            <p class="text-lg font-bold {analytics ? getHealthColor(healthStatusToString(analytics.overallHealthStatus)) : 'text-white'}">
                                {analytics ? healthStatusToString(analytics.overallHealthStatus) : 'Unknown'}
                            </p>
                            <p class="text-sm text-cyan-300 font-mono">System Health</p>
                        </div>
                    </div>
                    <div class="text-right">
                        {#if performanceMetrics}
                            <div class="text-sm font-mono {analytics ? getHealthColor(healthStatusToString(analytics.overallHealthStatus)) : 'text-white'}">
                                {performanceMetrics.systemHealth}%
                            </div>
                        {/if}
                    </div>
                </div>
            </CardContent>
        </Card>
    </div>

    {#if selectedMetric === 'performance'}
        <PerformancePanel {analytics} />
    {:else if selectedMetric === 'efficiency'}
        <EfficiencyPanel {analytics} />
    {:else if selectedMetric === 'resources'}
        <ResourcesPanel {analytics} {distributionData} />
    {:else if selectedMetric === 'trends'}
        <TrendsPanel {analytics} {distributionData} />
    {/if}

    {#if analytics}
        <Card class="bg-gradient-to-br from-slate-800/80 to-slate-700/80 border border-cyan-500/30">
            <CardHeader>
                <div class="flex items-center justify-between">
                    <div class="flex items-center space-x-3">
                        <div class="p-2 bg-gradient-to-br from-cyan-600 to-purple-600 rounded-lg">
                            <Activity class="w-5 h-5 text-white" />
                        </div>
                        <CardTitle class="text-lg font-bold text-transparent bg-gradient-to-r from-cyan-300 to-purple-300 bg-clip-text">
                            System Summary
                        </CardTitle>
                    </div>
                    <Badge variant="outline" class="bg-{getHealthColor(healthStatusToString(analytics.overallHealthStatus)).replace('text-', '')}/20">
                        {healthStatusToString(analytics.overallHealthStatus)}
                    </Badge>
                </div>
            </CardHeader>
            <CardContent>
                <div class="grid grid-cols-2 md:grid-cols-4 gap-4 text-sm">
                    <div>
                        <span class="text-slate-400">Total Jobs:</span>
                        <div class="font-mono font-bold text-white">{analytics.totalJobs}</div>
                    </div>
                    <div>
                        <span class="text-slate-400">Success Rate:</span>
                        <div class="font-mono font-bold text-green-400">{(analytics.successRate * 100).toFixed(1)}%</div>
                    </div>
                    <div>
                        <span class="text-slate-400">Avg Duration:</span>
                        <div class="font-mono font-bold text-blue-400">{formatDuration(analytics.averageExecutionTimeMinutes)}</div>
                    </div>
                    <div>
                        <span class="text-slate-400">Conflicts:</span>
                        <div class="font-mono font-bold text-orange-400">{analytics.conflictCount}</div>
                    </div>
                </div>
            </CardContent>
        </Card>
    {/if}
</div>
