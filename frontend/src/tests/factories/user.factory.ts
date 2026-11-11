export interface MockUser {
  id: string;
  email: string;
  firstName: string;
  lastName: string;
  roles: string[];
  preferences?: Record<string, unknown>;
  subscription?: Record<string, unknown>;
  stats?: Record<string, unknown>;
}

export function createUser(overrides: Partial<MockUser> = {}): MockUser {
  return {
    id: 'user-123',
    email: 'test@sailnexus.com',
    firstName: 'Test',
    lastName: 'User',
    roles: ['User'],
    preferences: {
      theme: 'auto',
      currency: 'USD',
      lengthUnit: 'ft',
    },
    subscription: {
      plan: 'free',
      status: 'active',
      features: [],
    },
    stats: {
      favoritesCount: 0,
      alertsCount: 0,
      savedSearchesCount: 0,
    },
    ...overrides
  };
}

export function createAdminUser(overrides: Partial<MockUser> = {}): MockUser {
  return createUser({
    id: 'admin-1',
    email: 'admin@sailnexus.com',
    firstName: 'Admin',
    lastName: 'User',
    roles: ['Admin', 'User'],
    subscription: { plan: 'admin', status: 'active', features: ['all'] },
    ...overrides
  });
}

export function createProUser(overrides: Partial<MockUser> = {}): MockUser {
  return createUser({
    id: 'pro-1',
    email: 'pro@sailnexus.com',
    firstName: 'Pro',
    lastName: 'User',
    roles: ['User'],
    subscription: { plan: 'pro', status: 'active', features: ['deal_analysis', 'price_history'] },
    ...overrides
  });
}

/**
 * Create a fake JWT token for testing.
 * Uses btoa to create a base64-encoded JWT-like structure.
 * Roles go under the "role" key because JwtSecurityTokenHandler's default
 * outbound claim map translates ClaimTypes.Role → "role" during serialization.
 */
export function createFakeJwt(payload: Record<string, unknown> = {}): string {
  const header = btoa(JSON.stringify({ alg: 'HS256', typ: 'JWT' }));
  const body = btoa(JSON.stringify({
    sub: 'user-123',
    email: 'test@sailnexus.com',
    role: ['User'],
    exp: Math.floor(Date.now() / 1000) + 3600,
    ...payload
  }));
  const signature = btoa('fake-signature');
  return `${header}.${body}.${signature}`;
}

export function createExpiredJwt(): string {
  return createFakeJwt({
    exp: Math.floor(Date.now() / 1000) - 3600 // Expired 1 hour ago
  });
}
