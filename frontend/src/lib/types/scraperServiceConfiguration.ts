// Hand-written supplement to the OpenAPI codegen output.
export interface ScraperServiceConfiguration {
  id: number;

  // Service Connection Settings
  pythonServiceUrl: string;
  pythonServicePort: number;

  // Request Handling Settings
  delayBetweenRequests: number;
  requestTimeout: number;
  retryAttempts: number;

  // Scraping Limits
  maxPagesPerScraper: number;
  maxDepth: number;
  maxListingsToProcess: number;

  // Content Filtering Thresholds
  scoreThreshold: number;
  relevanceThreshold: number;

  // Browser Behavior Settings
  simulateUser: boolean;
  headless: boolean;
  respectRobotsTxt: boolean;
  enableSessionPersistence: boolean;
  userAgent: string;

  // Proxy Configuration
  enableProxies: boolean;
  proxyProvider: string;
  proxyEndpoint: string;

  // Audit Fields
  createdAt?: string;
  updatedAt?: string;
}

export interface UpdateScraperServiceConfigurationRequest {
  // Service Connection Settings
  pythonServiceUrl?: string;
  pythonServicePort?: number;

  // Request Handling Settings
  delayBetweenRequests?: number;
  requestTimeout?: number;
  retryAttempts?: number;

  // Scraping Limits
  maxPagesPerScraper?: number;
  maxDepth?: number;
  maxListingsToProcess?: number;

  // Content Filtering Thresholds
  scoreThreshold?: number;
  relevanceThreshold?: number;

  // Browser Behavior Settings
  simulateUser?: boolean;
  headless?: boolean;
  respectRobotsTxt?: boolean;
  enableSessionPersistence?: boolean;
  userAgent?: string;

  // Proxy Configuration
  enableProxies?: boolean;
  proxyProvider?: string;
  proxyEndpoint?: string;
}
