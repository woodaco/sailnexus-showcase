// Hand-written supplement to the OpenAPI codegen output.
export interface ScraperPerformanceDto {
    responseTimes: PerformanceDataPointDto[];
    successRates: PerformanceDataPointDto[];
}

export interface PerformanceDataPointDto {
    timestamp: string;
    value: number;
}