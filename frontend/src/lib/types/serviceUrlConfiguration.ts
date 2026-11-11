export interface ServiceUrlConfiguration {
  id: number;

  // Internal URLs (for Python/Docker)
  qdrantUrl: string;
  flareSolverrUrl: string;
  backendUrl: string;
  redisUrl: string;

  // External URLs (for ASP.NET on host)
  qdrantUrlExternal: string;
  flareSolverrUrlExternal: string;
  redisUrlExternal: string;

  // Feature flags
  qdrantEnabled: boolean;
  flareSolverrEnabled: boolean;
  redisEnabled: boolean;

  // Timeouts
  connectionTimeoutSeconds: number;
  readTimeoutSeconds: number;

  createdAt?: string;
  updatedAt?: string;
}

export interface UpdateServiceUrlConfigurationRequest {
  // Internal URLs (for Python/Docker)
  qdrantUrl?: string;
  flareSolverrUrl?: string;
  backendUrl?: string;
  redisUrl?: string;

  // External URLs (for ASP.NET on host)
  qdrantUrlExternal?: string;
  flareSolverrUrlExternal?: string;
  redisUrlExternal?: string;

  // Feature flags
  qdrantEnabled?: boolean;
  flareSolverrEnabled?: boolean;
  redisEnabled?: boolean;

  // Timeouts
  connectionTimeoutSeconds?: number;
  readTimeoutSeconds?: number;
}
