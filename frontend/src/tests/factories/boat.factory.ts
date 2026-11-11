import type { Boat, BoatListing, BoatImage, PriceHistory, DealAnalysisResult, MarketComparisonData } from '$lib/types/boat';

let idCounter = 1;

export function createBoatListing(overrides: Partial<BoatListing> = {}): BoatListing {
  const id = overrides.id ?? idCounter++;
  return {
    id,
    title: `${2020 + (id % 5)} Catalina 355`,
    make: 'Catalina',
    model: '355',
    year: 2020 + (id % 5),
    price: 150000 + id * 1000,
    lengthOverall: 35.5,
    beam: 12.0,
    draft: 5.8,
    city: 'San Diego',
    state: 'CA',
    country: 'US',
    source: 'yachtworld',
    sourceUrl: `https://yachtworld.com/boats/${id}`,
    mainImageUrl: `https://images.example.com/boat-${id}.jpg`,
    imageCount: 5,
    dealScore: 7.5,
    lastUpdatedDate: new Date().toISOString(),
    hasPriceReduction: false,
    createdAt: new Date().toISOString(),
    updatedAt: new Date().toISOString(),
    ...overrides
  } as BoatListing;
}

export function createBoat(overrides: Partial<Boat> = {}): Boat {
  const id = overrides.id ?? idCounter++;
  return {
    id,
    make: 'Catalina',
    model: '355',
    yearIntroduced: 2010,
    lengthOverall: 35.5,
    beam: 12.0,
    draft: 5.8,
    displacement: 15500,
    ballast: 5500,
    sailArea: 595,
    designer: 'Gerry Douglas',
    builder: 'Catalina Yachts',
    hullMaterial: 'Fiberglass',
    riggingTypeDetailed: 'Sloop',
    cabins: 2,
    berths: 6,
    heads: 1,
    isActive: true,
    createdDate: new Date().toISOString(),
    ...overrides
  } as Boat;
}

export function createBoatImage(overrides: Partial<BoatImage> = {}): BoatImage {
  const id = overrides.id ?? idCounter++;
  return {
    id,
    boatId: overrides.boatId ?? 1,
    url: `https://images.example.com/boat-${id}.jpg`,
    displayOrder: 0,
    isPrimary: true,
    ...overrides
  } as BoatImage;
}

export function createPriceHistory(overrides: Partial<PriceHistory> = {}): PriceHistory {
  return {
    date: new Date().toISOString(),
    price: 150000,
    source: 'yachtworld',
    ...overrides
  };
}

export function createMarketComparison(overrides: Partial<MarketComparisonData> = {}): MarketComparisonData {
  return {
    averagePrice: 155000,
    medianPrice: 152000,
    minPrice: 120000,
    maxPrice: 200000,
    sampleSize: 24,
    percentile: 42,
    ...overrides
  };
}

export function createDealAnalysis(overrides: Partial<DealAnalysisResult> = {}): DealAnalysisResult {
  return {
    boatId: 1,
    dealScore: 7.5,
    pricePerFoot: 4225,
    priceVsMarket: -5000,
    priceChangePercent: 0,
    hasRecentPriceReduction: false,
    daysOnMarket: 45,
    marketComparison: createMarketComparison(),
    analysis: 'Good value relative to market',
    strengths: ['Below market average', 'Well-maintained'],
    concerns: ['Higher engine hours'],
    recommendation: 'Consider making an offer',
    generatedAt: new Date().toISOString(),
    ...overrides
  };
}

export function resetBoatFactoryCounter() {
  idCounter = 1;
}
