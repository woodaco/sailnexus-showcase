<script lang="ts">
  import { onMount, onDestroy } from 'svelte';
  import { Chart, registerables } from 'chart.js';
  import 'chartjs-adapter-date-fns';
  import { apiService } from '$lib/services/apiService';

  Chart.register(...registerables);

  interface Props {
    metric: 'rule_success_rate' | 'rules_created' | 'rules_deactivated' | 'applications_volume';
    title: string;
    bucket?: 'hour' | 'day' | 'week' | 'month';
    days?: number;
  }

  const { metric, title, bucket = 'day', days = 30 }: Props = $props();

  let canvasEl: HTMLCanvasElement | undefined = $state();
  let chart: Chart | undefined;
  let loading = $state(true);
  let error = $state<string | null>(null);

  interface Point {
    bucket: string;
    successRate?: number;
    count?: number;
    succeeded?: number;
    failed?: number;
    skipped?: number;
    total?: number;
  }

  async function loadData() {
    loading = true;
    error = null;
    try {
      const since = new Date(Date.now() - days * 24 * 60 * 60 * 1000).toISOString();
      const until = new Date().toISOString();
      const res = await apiService.get<{ points: Point[] }>(
        `/api/SemanticIntelligence/learning/timeseries?metric=${metric}&from=${since}&to=${until}&bucket=${bucket}`
      );
      if (!res.success || !res.data) throw new Error(res.error || 'Timeseries fetch failed');
      buildChart(res.data.points ?? []);
    } catch (err) {
      error = err instanceof Error ? err.message : 'Failed to load chart data';
    } finally {
      loading = false;
    }
  }

  function buildChart(points: Point[]) {
    if (!canvasEl) return;
    chart?.destroy();

    const labels = points.map((p) => new Date(p.bucket));
    let datasets: { label: string; data: number[]; borderColor: string; backgroundColor: string; tension?: number; fill?: boolean; stack?: string }[];

    switch (metric) {
      case 'rule_success_rate':
        datasets = [
          {
            label: 'Success rate %',
            data: points.map((p) => Math.round((p.successRate ?? 0) * 100)),
            borderColor: '#4338ca',
            backgroundColor: 'rgba(67, 56, 202, 0.15)',
            tension: 0.3,
            fill: true,
          },
        ];
        break;
      case 'rules_created':
        datasets = [
          {
            label: 'Rules created',
            data: points.map((p) => p.count ?? 0),
            borderColor: '#15803d',
            backgroundColor: 'rgba(21, 128, 61, 0.2)',
            tension: 0.2,
            fill: true,
          },
        ];
        break;
      case 'rules_deactivated':
        datasets = [
          {
            label: 'Rules deactivated',
            data: points.map((p) => p.count ?? 0),
            borderColor: '#b91c1c',
            backgroundColor: 'rgba(185, 28, 28, 0.2)',
            tension: 0.2,
            fill: true,
          },
        ];
        break;
      case 'applications_volume':
        datasets = [
          { label: 'Succeeded', data: points.map((p) => p.succeeded ?? 0), borderColor: '#15803d', backgroundColor: 'rgba(21, 128, 61, 0.4)', stack: 'a' },
          { label: 'Failed', data: points.map((p) => p.failed ?? 0), borderColor: '#b91c1c', backgroundColor: 'rgba(185, 28, 28, 0.4)', stack: 'a' },
          { label: 'Skipped', data: points.map((p) => p.skipped ?? 0), borderColor: '#6b7280', backgroundColor: 'rgba(107, 114, 128, 0.4)', stack: 'a' },
        ];
        break;
    }

    chart = new Chart(canvasEl, {
      type: metric === 'applications_volume' ? 'bar' : 'line',
      data: { labels, datasets },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: { display: metric === 'applications_volume', position: 'top' },
        },
        scales: {
          x: {
            type: 'time',
            time: { unit: bucket === 'hour' ? 'hour' : bucket === 'week' ? 'week' : bucket === 'month' ? 'month' : 'day' },
            grid: { display: false },
          },
          y: {
            beginAtZero: true,
            stacked: metric === 'applications_volume',
          },
        },
      },
    });
  }

  onMount(loadData);
  onDestroy(() => chart?.destroy());
</script>

<div class="ts-card">
  <div class="ts-card-header">
    <h4>{title}</h4>
    <button type="button" class="btn-mini" onclick={loadData}>↻</button>
  </div>
  <div class="ts-card-body">
    {#if loading}
      <p class="state">Loading…</p>
    {:else if error}
      <p class="state error">{error}</p>
    {/if}
    <div class="canvas-wrap" class:hidden={loading || error}>
      <canvas bind:this={canvasEl}></canvas>
    </div>
  </div>
</div>

<style>
  .ts-card { background: white; border: 1px solid #e2e8f0; border-radius: 8px; padding: 1rem; }
  .ts-card-header { display: flex; justify-content: space-between; align-items: center; margin-bottom: 0.5rem; }
  .ts-card-header h4 { margin: 0; color: #1a365d; font-size: 0.95rem; }
  .btn-mini { background: none; border: 1px solid #e2e8f0; border-radius: 4px; padding: 0.2rem 0.5rem; cursor: pointer; }
  .ts-card-body { position: relative; }
  .canvas-wrap { height: 220px; }
  .canvas-wrap.hidden { display: none; }
  .state { color: #6b7280; padding: 0.5rem 0; }
  .state.error { color: #b91c1c; }
</style>
