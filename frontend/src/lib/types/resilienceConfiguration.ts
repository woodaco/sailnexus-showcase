export interface ResilienceConfiguration {
  id: number;

  // General Retry Settings
  maxRetries: number;
  baseDelaySeconds: number;
  maxDelaySeconds: number;
  timeoutSeconds: number;

  // Circuit Breaker Settings
  circuitBreakerFailureThreshold: number;
  circuitBreakerDurationSeconds: number;
  enableCircuitBreaker: boolean;

  // Bulkhead Settings
  bulkheadMaxParallelization: number;
  bulkheadMaxQueuingActions: number;

  // Python Scraper Service Settings
  pythonScraperMaxRetries: number;
  pythonScraperBaseDelay: number;
  pythonScraperMaxDelay: number;
  pythonScraperTimeout: number;
  pythonScraperCBDuration: number;

  // Audit Fields
  createdAt?: string;
  updatedAt?: string;
}

export interface UpdateResilienceConfigurationRequest {
  // General Retry Settings
  maxRetries?: number;
  baseDelaySeconds?: number;
  maxDelaySeconds?: number;
  timeoutSeconds?: number;

  // Circuit Breaker Settings
  circuitBreakerFailureThreshold?: number;
  circuitBreakerDurationSeconds?: number;
  enableCircuitBreaker?: boolean;

  // Bulkhead Settings
  bulkheadMaxParallelization?: number;
  bulkheadMaxQueuingActions?: number;

  // Python Scraper Service Settings
  pythonScraperMaxRetries?: number;
  pythonScraperBaseDelay?: number;
  pythonScraperMaxDelay?: number;
  pythonScraperTimeout?: number;
  pythonScraperCBDuration?: number;
}
