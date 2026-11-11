// Location Intelligence TypeScript types
// Converted from C# DTOs in DTOs/LocationIntelligence/LocationIntelligenceDtos.cs

/**
 * Basic boat listing reference for location intelligence
 */
export interface BoatListing {
  id: number;
  title: string;
  location: string;
  latitude?: number;
  longitude?: number;
  price?: number;
}

/**
 * Location scoring result with detailed breakdown
 */
export interface LocationScoreDto {
  boatListingId: number;
  location: string;
  overallScore: number;

  // Component scores (0-100). Mirror backend SailNexus.DTOs.Location.LocationScoreDto.
  demandScore: number;
  accessibilityScore: number;
  marketConditionsScore: number;
  travelCostScore: number;
  userPreferenceScore: number;
  competitionScore: number;
  economicScore: number;

  /** Per-component score map, e.g. { Demand: 75.5, Accessibility: 60 }. */
  scoreBreakdown: Record<string, number>;

  // Narrative insights.
  explanation: string;
  positives: string[];
  considerations: string[];
  challenges: string[];
  recommendations: string[];

  // Qualitative summary labels, derived server-side from the component scores
  // (previously fabricated on the client and always empty).
  marketActivity: string;       // High | Moderate | Low
  competitionLevel: string;     // Low | Moderate | High
  accessibilityLevel: string;   // Excellent | Good | Moderate | Limited
  primaryFactors: string[];
  demandFactors: string[];
  economicFactors: string[];
  /** Formatted driving time from the user's home (empty when no home set). */
  travelTime: string;

  /** Travel analysis — populated only when the user has a home location. */
  travelAnalysis?: TravelAnalysisDto | null;
  calculatedAt: string;
}

/**
 * Market hotspot information
 */
export interface MarketHotspotDto {
  id?: string;
  location: string;
  latitude: number;
  longitude: number;
  activeListings: number;
  totalListings?: number;
  averagePrice: number;
  /** Null when the location has no qualifying listings to compute a median. */
  medianPrice?: number | null;
  priceChange?: number;
  demandScore: number;
  marketVelocity: number;
  averageDaysOnMarket: number;
  marketTrend: string;
  marketType?: string;
  activityLevel?: string;
  insights?: string[];
  popularBoatTypes: string[];
  distanceFromUser?: number;
  estimatedTravelCost?: TravelCostDto;
}

/**
 * Location recommendation with rationale
 */
export interface LocationRecommendationDto {
  location: string;
  state: string;
  latitude: number;
  longitude: number;
  score: number;
  rationale: string;
  
  matchingBoats: number;
  averagePrice: number;
  medianPrice: number;
  priceRange: string;
  
  travelCost: number;
  travelDistance: number;
  recommendedTravelMethod: string;
  
  advantages: string[];
  considerations: string[];
  topMarinas: string[];
}

/**
 * Seasonal location insights
 */
export interface SeasonalLocationInsightsDto {
  location: string;
  currentSeason: string;
  seasonalDemandMultiplier: number;
  seasonalPriceVariance: number;
  
  bestBuyingSeason: string;
  bestBuyingMonths?: string[];
  worstBuyingSeason: string;
  currentSeasonAdvice: string;
  advice?: string[];
  description?: string;
  
  seasonalTrends: SeasonalTrendDto[];
  weatherConsiderations: string[];
  marketTimingTips: string[];
}

/**
 * Seasonal trend data
 */
export interface SeasonalTrendDto {
  season: string;
  demandMultiplier: number;
  averagePriceChange: number;
  averageInventory: number;
  averageDaysOnMarket: number;
  description: string;
}

/**
 * Travel analysis result
 */
export interface TravelAnalysisDto {
  boatListingId: number;
  boatTitle: string;
  location: string;
  
  distance: number;
  drivingOption?: DrivingRouteDto;
  flightOption?: FlightTravelDto;
  
  recommendedMethod: string;
  recommendedCost: number;
  recommendationReason: string;
  
  logisticsNotes: string[];
  travelTips: string[];
  
  boatShippingCosts?: ShippingCostDto;
}

/**
 * Simple travel cost calculation
 */
export interface TravelCostDto {
  distance: number;
  estimatedCost: number;
  travelMethod: string;
  travelTimeHours?: number;
  notes: string[];
}

/**
 * Flight option details
 */
export interface FlightOptionDto {
  fromAirport: string;
  toAirport: string;
  departureTime: string; // ISO date string
  arrivalTime: string; // ISO date string
  price: number;
  airline: string;
  stops: number;
  duration: string;
  bookingUrl?: string;
}

/**
 * Driving option details
 */
export interface DrivingOptionDto {
  distance: number;
  duration: string;
  estimatedFuelCost: number;
  tolls?: number;
  totalCost: number;
  route: string;
}

/**
 * Flight travel details
 */
export interface FlightTravelDto {
  nearestAirport: string;
  airportDistance: number;
  estimatedFlightCost: number;
  totalTravelTime: number;
  flightOptions: FlightOptionDto[];
  carRentalCost?: number;
  totalCost: number;
}

/**
 * Boat shipping cost analysis
 */
export interface ShippingCostDto {
  overlandCost: number;
  seaTransportCost?: number;
  distance: number;
  recommendedMethod: string;
  requirements: string[];
  considerations: string[];
  estimatedDays: number;
}

/**
 * Multi-boat trip optimization result. Mirrors the backend
 * SailNexus.DTOs.Location.TripOptimizationDto exactly (camelCase on the wire).
 * The previous shape was fabricated (flat optimizedRoute/totalCost/totalDays/
 * travelMethod/recommendations) and matched nothing the API sends, so every
 * stat in the review step rendered NaN/blank.
 */
export interface TripOptimizationDto {
  optimizationId: string;
  calculatedAt: string;
  startingPoint: string;
  startLatitude: number;
  startLongitude: number;
  returnsToStart: boolean;
  boatCount: number;
  stops: TripStopDto[];
  segments: OptimizedRouteSegmentDto[];
  summary: TripSummaryDto;
  recommendedMethod: string;
  recommendedCost: number;
  recommendationReason: string;
  drivingDetails?: TripDrivingDetailsDto | null;
  flyingDetails?: TripFlyingDetailsDto | null;
  costComparison: TripCostComparisonDto;
  logisticsNotes: string[];
  travelTips: string[];
  warnings: string[];
  isSuccess: boolean;
  errorMessage?: string | null;
}

/**
 * One stop in the optimized trip. Mirrors backend TripStopDto.
 */
export interface TripStopDto {
  stopNumber: number;
  boatListingId: number;
  boatTitle: string;
  boatPrice?: number | null;
  boatImageUrl?: string | null;
  location: string;
  city?: string | null;
  state?: string | null;
  latitude: number;
  longitude: number;
  distanceFromPrevious: number;
  cumulativeDistance: number;
  drivingTimeFromPrevious: number;
  cumulativeDrivingTime: number;
  travelCostFromPrevious: number;
  cumulativeTravelCost: number;
  /** Recommended hours to spend at this stop. */
  recommendedTimeAtStop: number;
  notes: string[];
}

/** Summary statistics for the whole trip. Mirrors backend TripSummaryDto. */
export interface TripSummaryDto {
  totalDistance: number;
  totalDrivingTime: number;
  totalTravelCost: number;
  overnightStays: number;
  hotelCost: number;
  fuelCost: number;
  foodCost: number;
  tollCost: number;
  tripDays: number;
  totalBoatValue: number;
  costPerBoat: number;
}

/** Segment between two stops. Mirrors backend OptimizedRouteSegmentDto. */
export interface OptimizedRouteSegmentDto {
  segmentNumber: number;
  fromLocation: string;
  fromLatitude: number;
  fromLongitude: number;
  toLocation: string;
  toLatitude: number;
  toLongitude: number;
  distance: number;
  drivingTimeHours: number;
  recommendedMethod: string;
  estimatedCost: number;
  requiresOvernight: boolean;
  notes: string[];
}

/** Driving-specific trip details. Mirrors backend TripDrivingDetailsDto. */
export interface TripDrivingDetailsDto {
  totalMiles: number;
  totalDrivingHours: number;
  fuelCost: number;
  tollCost: number;
  foodCost: number;
  hotelCost: number;
  totalCost: number;
  overnightStays: number;
  tripDays: number;
  pros: string[];
  cons: string[];
}

/** Flying-specific trip details. Mirrors backend TripFlyingDetailsDto. */
export interface TripFlyingDetailsDto {
  flightCost: number;
  carRentalDays: number;
  carRentalCost: number;
  hotelCost: number;
  totalCost: number;
  departureAirport: string;
  arrivalAirport: string;
  tripDays: number;
  pros: string[];
  cons: string[];
}

/** Cost comparison between travel methods. Mirrors backend TripCostComparisonDto. */
export interface TripCostComparisonDto {
  drivingTotalCost: number;
  flyingTotalCost: number;
  costDifference: number;
  timeDifferenceHours: number;
  cheaperMethod: string;
  fasterMethod: string;
  recommendationSummary: string;
}

/**
 * Driving route calculation
 */
export interface DrivingRouteDto {
  distance: number;
  estimatedTimeHours: number;
  fuelCost: number;
  totalCost: number;
  routeNotes: string[];
  requiresOvernight: boolean;
  hotelCost?: number;
}

/**
 * User location preferences input
 */
export interface UserLocationPreferencesDto {
  homeLatitude?: number;
  homeLongitude?: number;
  homeCity?: string;
  homeState?: string;
  homeCountry?: string;
  
  maxTravelDistance: number;
  travelBudget: number;
  
  preferCoastal: boolean;
  preferFreshwater: boolean;
  preferMajorMarinas: boolean;
  avoidHurricaneZones: boolean;
  preferNearAirports: boolean;
  
  preferredStates: string[];
  avoidStates: string[];
  preferredRegions: string[];
  
  willingToFly: boolean;
  preferDrivable: boolean;
  considerShipping: boolean;
  maxFlightCost: number;
}

/**
 * API request types
 */
export interface GetLocationScoreRequest {
  boatId: number;
}

export interface GetMarketHotspotsRequest {
  latitude?: number;
  longitude?: number;
  radiusMiles?: number;
  maxResults?: number;
}

export interface GetSeasonalInsightsRequest {
  latitude?: number;
  longitude?: number;
  city?: string;
  state?: string;
}

export interface GetTravelAnalysisRequest {
  boatId: number;
  userLatitude?: number;
  userLongitude?: number;
}

