<script lang="ts">
  import {
    Chart,
    RadarController,
    RadialLinearScale,
    PointElement,
    LineElement,
    Filler,
    Tooltip,
    Legend
  } from 'chart.js';
  import { onMount, onDestroy } from 'svelte';
  import { getChartThemeColors, getDatasetColor, setupThemeWatcher } from '$lib/utils/chartColors';
  import type { BoatListing } from '$lib/types/boat';

  interface Props {
    boats: BoatListing[];
    height?: number;
  }

  let { boats, height = 400 }: Props = $props();

  let canvas = $state<HTMLCanvasElement>();
  let chart: Chart<'radar'>;
  let isDark = $state(false);
  let cleanupThemeWatch: (() => void) | undefined;

  Chart.register(
    RadarController,
    RadialLinearScale,
    PointElement,
    LineElement,
    Filler,
    Tooltip,
    Legend
  );

  interface SpecMetric {
    key: string;
    label: string;
    extract: (boat: BoatListing) => number;
  }

  const specMetrics: SpecMetric[] = [
    { key: 'lengthOverall', label: 'Length (LOA)', extract: (b) => b.lengthOverall || 0 },
    { key: 'beam', label: 'Beam', extract: (b) => b.beam || 0 },
    { key: 'draft', label: 'Draft', extract: (b) => b.draft || 0 },
    { key: 'displacement', label: 'Displacement', extract: (b) => b.displacement || 0 },
    { key: 'sailArea', label: 'Sail Area', extract: (b) => b.sailArea || 0 },
    { key: 'engineHP', label: 'Engine HP', extract: (b) => b.engineHP || 0 },
    { key: 'fuelCapacity', label: 'Fuel Cap.', extract: (b) => b.fuelCapacity || 0 },
    { key: 'waterCapacity', label: 'Water Cap.', extract: (b) => b.waterCapacity || 0 },
  ];

  // Normalize values to 0-100 scale for radar chart
  function normalizeValues(boats: BoatListing[]): { labels: string[]; datasets: { label: string; data: number[]; raw: number[] }[] } {
    // Filter to metrics where at least one boat has data
    const activeMetrics = specMetrics.filter(metric =>
      boats.some(boat => metric.extract(boat) > 0)
    );

    if (activeMetrics.length < 3) {
      return { labels: [], datasets: [] };
    }

    const labels = activeMetrics.map(m => m.label);

    // Find max for each metric across all boats
    const maxValues = activeMetrics.map(metric =>
      Math.max(...boats.map(boat => metric.extract(boat)), 1)
    );

    const datasets = boats.map(boat => ({
      label: `${boat.year || ''} ${boat.make || ''} ${boat.model || ''}`.trim(),
      data: activeMetrics.map((metric, i) => {
        const val = metric.extract(boat);
        return val > 0 ? Math.round((val / maxValues[i]) * 100) : 0;
      }),
      raw: activeMetrics.map(metric => metric.extract(boat))
    }));

    return { labels, datasets };
  }

  function createChart() {
    if (!canvas) return;

    const themeColors = getChartThemeColors(isDark);
    const normalized = normalizeValues(boats);

    if (normalized.labels.length < 3) return;

    const chartDatasets = normalized.datasets.map((ds, i) => {
      const dsColor = getDatasetColor(isDark, i);
      return {
        label: ds.label,
        data: ds.data,
        backgroundColor: dsColor.bgSubtle,
        borderColor: dsColor.border,
        borderWidth: 2,
        pointBackgroundColor: dsColor.border,
        pointBorderColor: isDark ? '#1e293b' : '#ffffff',
        pointBorderWidth: 2,
        pointRadius: 4,
        pointHoverRadius: 6,
      };
    });

    // Store raw values for tooltip
    const rawData = normalized.datasets;

    chart = new Chart(canvas, {
      type: 'radar',
      data: {
        labels: normalized.labels,
        datasets: chartDatasets,
      },
      options: {
        responsive: true,
        maintainAspectRatio: false,
        plugins: {
          legend: {
            position: 'top',
            labels: {
              color: themeColors.text,
              font: { size: 12 },
              usePointStyle: true,
              pointStyle: 'circle',
              padding: 16,
            }
          },
          tooltip: {
            backgroundColor: themeColors.tooltipBg,
            titleColor: themeColors.tooltipText,
            bodyColor: themeColors.tooltipText,
            borderColor: themeColors.tooltipBorder,
            borderWidth: 1,
            padding: 12,
            callbacks: {
              label: (context) => {
                const datasetIndex = context.datasetIndex;
                const dataIndex = context.dataIndex;
                const rawValue = rawData[datasetIndex]?.raw[dataIndex] || 0;
                const metricLabel = normalized.labels[dataIndex];
                const boatLabel = rawData[datasetIndex]?.label || '';

                let formattedValue: string;
                if (metricLabel.includes('Length') || metricLabel.includes('Beam') || metricLabel.includes('Draft')) {
                  formattedValue = `${rawValue}'`;
                } else if (metricLabel.includes('Displacement')) {
                  formattedValue = `${rawValue.toLocaleString()} lbs`;
                } else if (metricLabel.includes('Sail Area')) {
                  formattedValue = `${rawValue.toLocaleString()} sq ft`;
                } else if (metricLabel.includes('HP')) {
                  formattedValue = `${rawValue} HP`;
                } else if (metricLabel.includes('Cap')) {
                  formattedValue = `${rawValue} gal`;
                } else {
                  formattedValue = rawValue.toLocaleString();
                }

                return `${boatLabel}: ${formattedValue}`;
              }
            }
          }
        },
        scales: {
          r: {
            beginAtZero: true,
            max: 100,
            ticks: {
              display: false,
              stepSize: 20,
            },
            grid: {
              color: themeColors.grid,
            },
            angleLines: {
              color: themeColors.grid,
            },
            pointLabels: {
              color: themeColors.text,
              font: { size: 11, weight: 'bold' as const },
            }
          }
        }
      }
    });
  }

  function updateChart() {
    if (chart) {
      chart.destroy();
    }
    createChart();
  }

  onMount(() => {
    const watcher = setupThemeWatcher((dark) => {
      isDark = dark;
      updateChart();
    });
    isDark = watcher.isDark;
    cleanupThemeWatch = watcher.cleanup;

    createChart();
  });

  onDestroy(() => {
    if (chart) chart.destroy();
    if (cleanupThemeWatch) cleanupThemeWatch();
  });

  // Re-render when boats change
  $effect(() => {
    if (boats && canvas) {
      updateChart();
    }
  });
</script>

{#if boats.length >= 2}
  {@const normalized = normalizeValues(boats)}
  {#if normalized.labels.length >= 3}
    <div class="w-full" style="height: {height}px">
      <canvas bind:this={canvas} aria-label="Boat specifications radar comparison chart"></canvas>
    </div>
  {:else}
    <div class="flex items-center justify-center py-8 text-muted-foreground text-sm">
      Not enough specification data available for radar comparison.
    </div>
  {/if}
{/if}
