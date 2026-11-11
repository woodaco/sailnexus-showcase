import type { ScraperConfiguration, ScraperRun } from '$lib/types/scraper';

let idCounter = 100;

export function createScraperConfiguration(overrides: Partial<ScraperConfiguration> = {}): ScraperConfiguration {
  const id = overrides.id ?? idCounter++;
  return {
    id,
    name: `Test Scraper ${id}`,
    description: 'Test scraper configuration',
    targetUrl: 'https://example.com/boats',
    isActive: true,
    intervalMinutes: 60,
    status: 'Idle',
    successfulRuns: 10,
    failedRuns: 1,
    totalItemsScraped: 250,
    createdAt: new Date().toISOString(),
    updatedAt: new Date().toISOString(),
    ...overrides
  } as ScraperConfiguration;
}

export function createScraperRun(overrides: Partial<ScraperRun> = {}): ScraperRun {
  const id = overrides.id ?? idCounter++;
  return {
    id,
    scraperConfigurationId: 1,
    scraperName: 'Test Scraper',
    startTime: new Date().toISOString(),
    status: 'Completed',
    itemsFound: 20,
    itemsProcessed: 18,
    itemsAdded: 5,
    itemsUpdated: 13,
    itemsSkipped: 2,
    itemsErrored: 0,
    ...overrides
  } as ScraperRun;
}

export function resetScraperFactoryCounter() {
  idCounter = 100;
}
