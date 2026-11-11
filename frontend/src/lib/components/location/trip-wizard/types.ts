export interface TripDetails {
  startDate: Date;
  endDate: Date;
  travelers: number;
  budget: number;
  /** 'auto' | 'driving' | 'flying' */
  preferredTravelMethod: string;
  includeShipping: boolean;
  homeLocation: { latitude: number; longitude: number; city: string; state: string };
}
