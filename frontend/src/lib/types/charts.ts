import type { ChartType, ChartDataset } from 'chart.js';

/** Context passed to Chart.js tooltip callbacks */
export interface ChartTooltipItem {
    dataIndex: number;
    datasetIndex: number;
    dataset: ChartDataset;
    raw: unknown;
    formattedValue: string;
    label: string;
    parsed: { x: number; y: number };
}

/** Context for Chart.js scale tick callbacks */
export interface ChartScaleContext {
    tick: { value: number; label: string };
    index: number;
    type: string;
}

/** Context for Chart.js plugin callbacks */
export interface ChartPluginContext {
    chart: { data: { datasets: ChartDataset[] }; update: () => void };
    type: ChartType;
}

/** A generic data point used across chart components */
export interface ChartDataPoint {
    label: string;
    value: number;
    date?: string;
    count?: number;
    category?: string;
}

/** Category data for pie/doughnut charts */
export interface ChartCategory {
    label: string;
    value: number;
    color?: string;
    percentage?: number;
}

/** Cluster analysis data point */
export interface ClusterDataPoint {
    x: number;
    y: number;
    label?: string;
    category?: string;
    coherence?: number;
    size?: number;
    clusterLabel?: string;
    coherenceScore?: number;
    marketCategory?: string;
    keyCharacteristics?: string[];
}

/** Price trend data point */
export interface PriceTrendDataPoint {
    x: string | number | Date;
    y: number;
    label?: string;
    date?: string;
    avgLength?: number;
    volume?: number;
}

/** Semantic analysis data point */
export interface SemanticDataPoint {
    x: number;
    y: number;
    label?: string;
    success?: boolean;
    confidence?: number;
    processingTime?: number;
    createdAt?: string;
    timestamp?: string;
    processingTimeMs?: number;
    analysisType?: string;
}


/** Value analysis boat data point */
export interface ValueAnalysisDataPoint {
    x: number;
    y: number;
    label?: string;
    dealScore?: number;
    make?: string;
    model?: string;
    year?: number;
    length?: number;
    pricePerFoot?: number;
    condition?: string;
    manufacturer?: string;
    blueWaterRating?: number;
    r?: number;
    title?: string;
    age?: number;
    location?: string;
}

/** Real-time performance data point */
export interface PerformanceDataPoint {
    timestamp: string | Date;
    processingTime: number;
    confidenceScore: number;
    successRate: number;
    activeAnalyses: number;
    queueLength: number;
}

/** Market distribution price map */
export interface MarketDistributionPriceMap {
    [label: string]: number;
}
