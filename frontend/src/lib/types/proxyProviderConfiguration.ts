export type ProxyProviderType = 'IPRoyal' | 'BrightData' | 'Oxylabs' | 'SmartProxy';

export type ProxySessionType = 'rotating' | 'sticky';

export type ProxyProtocol = 'http' | 'https' | 'socks5';

export interface ProxyProviderConfiguration {
  id: number;
  providerType: string;
  name: string;
  isEnabled: boolean;

  // Credentials - stored in .env, not in database
  credentialsConfigKey?: string;
  hasCredentials: boolean;

  // Endpoint Configuration
  proxyHost?: string;
  proxyPort: number;
  protocol: string;

  // Proxy Settings
  country?: string;
  city?: string;
  state?: string;
  sessionType: string;
  sessionDurationMinutes: number;
  useResidential: boolean;
  useDatacenter: boolean;
  useMobile: boolean;

  // Rate Limiting
  maxRequestsPerMinute: number;
  maxConcurrentConnections: number;
  connectionTimeoutSeconds: number;

  // Health & Metrics (read-only)
  totalRequests: number;
  successfulRequests: number;
  failedRequests: number;
  averageResponseTimeMs: number;
  successRate: number;
  lastUsedAt?: string;
  lastErrorMessage?: string;
  lastErrorAt?: string;

  // Audit Fields
  createdAt?: string;
  updatedAt?: string;
}

export interface CreateProxyProviderConfigurationRequest {
  providerType: string;
  name: string;
  isEnabled?: boolean;

  // Credentials config key path (e.g., "ProxyProviders:IPRoyal")
  credentialsConfigKey?: string;

  // Endpoint Configuration
  proxyHost?: string;
  proxyPort?: number;
  protocol?: string;

  // Proxy Settings
  country?: string;
  city?: string;
  state?: string;
  sessionType?: string;
  sessionDurationMinutes?: number;
  useResidential?: boolean;
  useDatacenter?: boolean;
  useMobile?: boolean;

  // Rate Limiting
  maxRequestsPerMinute?: number;
  maxConcurrentConnections?: number;
  connectionTimeoutSeconds?: number;
}

export interface UpdateProxyProviderConfigurationRequest {
  providerType?: string;
  name?: string;
  isEnabled?: boolean;

  // Credentials config key path (e.g., "ProxyProviders:IPRoyal")
  credentialsConfigKey?: string;

  // Endpoint Configuration
  proxyHost?: string;
  proxyPort?: number;
  protocol?: string;

  // Proxy Settings
  country?: string;
  city?: string;
  state?: string;
  sessionType?: string;
  sessionDurationMinutes?: number;
  useResidential?: boolean;
  useDatacenter?: boolean;
  useMobile?: boolean;

  // Rate Limiting
  maxRequestsPerMinute?: number;
  maxConcurrentConnections?: number;
  connectionTimeoutSeconds?: number;
}

// Helper constants for dropdown options
export const PROXY_PROVIDER_TYPES: { value: ProxyProviderType; label: string }[] = [
  { value: 'IPRoyal', label: 'IPRoyal' },
  { value: 'BrightData', label: 'Bright Data' },
  { value: 'Oxylabs', label: 'Oxylabs' },
  { value: 'SmartProxy', label: 'SmartProxy' }
];

export const PROXY_SESSION_TYPES: { value: ProxySessionType; label: string; description: string }[] = [
  { value: 'rotating', label: 'Rotating', description: 'New IP for each request' },
  { value: 'sticky', label: 'Sticky', description: 'Same IP for session duration' }
];

export const PROXY_PROTOCOLS: { value: ProxyProtocol; label: string }[] = [
  { value: 'http', label: 'HTTP' },
  { value: 'https', label: 'HTTPS' },
  { value: 'socks5', label: 'SOCKS5' }
];

// Default proxy hosts for each provider
export const DEFAULT_PROXY_HOSTS: Record<ProxyProviderType, { host: string; port: number }> = {
  IPRoyal: { host: 'rotating-residential.iproyal.com', port: 32101 },
  BrightData: { host: 'brd.superproxy.io', port: 22225 },
  Oxylabs: { host: 'pr.oxylabs.io', port: 7777 },
  SmartProxy: { host: 'gate.smartproxy.com', port: 10000 }
};
