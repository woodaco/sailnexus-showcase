export type LoadBalancingStrategy = 'RoundRobin' | 'WeightedRoundRobin' | 'LeastConnections' | 'ResourceBased' | 'Performance';

export interface SystemSettings {
  id: number;
  applicationName: string;
  environment: string;
  timezone: string;
  maxConcurrentScrapers: number;
  defaultTimeout: number;
  retryAttempts: number;
  enableLogging: boolean;
  logLevel: string;

  // Scheduling Configuration
  loadBalancingStrategy: string;
  minDelayBetweenScrapersSeconds: number;
}

export interface UpdateSystemSettingsRequest {
  applicationName: string;
  environment: string;
  timezone: string;
  maxConcurrentScrapers: number;
  defaultTimeout: number;
  retryAttempts: number;
  enableLogging: boolean;
  logLevel: string;

  // Scheduling Configuration
  loadBalancingStrategy: string;
  minDelayBetweenScrapersSeconds: number;
}