/**
 * Celestial Navigation Lab — types and exercise data.
 */

export interface Star2Data {
  name: string;
  trueHs: number;
  ic: number;
  dip: number;
  altCorr: number;
  declination: number;
  gha: number;
  azimuth: number;
  intercept: number;
}

export interface Exercise {
  id: number;
  title: string;
  description: string;
  bodyType: 'sun' | 'star';
  /** True altitude the sextant should read (degrees) */
  trueHs: number;
  /** Index correction in arcminutes */
  ic: number;
  /** Dip correction in arcminutes (negative) */
  dip: number;
  /** Additional altitude correction in arcminutes */
  altCorr: number;
  /** Declination in decimal degrees (positive = N) */
  declination: number;
  /** GHA in decimal degrees (for exercises 2-3) */
  gha?: number;
  /** Assumed latitude (decimal degrees, positive = N) */
  assumedLat?: number;
  /** Assumed longitude (decimal degrees, positive = W) */
  assumedLon?: number;
  /** Actual latitude for the fix */
  actualLat?: number;
  /** Actual longitude for the fix */
  actualLon?: number;
  /** For star fix: second star data */
  star2?: Star2Data;
  /** Pre-computed azimuth for exercise 2 */
  azimuth?: number;
  /** Pre-computed intercept for exercise 2 (nm) */
  intercept?: number;
  starName?: string;
  star2Name?: string;
}

/** Phase within an exercise */
export type Phase = 'sight' | 'worksheet' | 'plotting' | 'done';

export const EXERCISES: Exercise[] = [
  {
    id: 1,
    title: 'Sun Noon Sight',
    description:
      'Measure the sun at local noon to find your latitude. At meridian passage the sun reaches its maximum altitude — no time or GHA needed.',
    bodyType: 'sun',
    trueHs: 65.25,
    ic: 2.0,
    dip: -3.0,
    altCorr: 15.7,
    declination: 23.2
  },
  {
    id: 2,
    title: 'Sun Morning Sight',
    description:
      'Take a timed sun sight. Use GHA and declination to calculate LHA, then find your line of position using the intercept method.',
    bodyType: 'sun',
    trueHs: 42.25,
    ic: 2.0,
    dip: -3.0,
    altCorr: 15.0,
    declination: 18.35,
    gha: 45.53,
    assumedLat: 34.0,
    assumedLon: 72.0,
    actualLat: 34.15,
    actualLon: 72.1,
    azimuth: 118,
    intercept: 8.2
  },
  {
    id: 3,
    title: 'Star Fix',
    description:
      'Sight two stars and plot crossing LOPs to fix your position. Your fix must be within 5nm of the actual position.',
    bodyType: 'star',
    trueHs: 49.5,
    ic: 1.5,
    dip: -3.0,
    altCorr: -0.9,
    declination: 89.26,
    gha: 315.8,
    assumedLat: 41.0,
    assumedLon: 50.0,
    actualLat: 41.18,
    actualLon: 50.25,
    starName: 'Polaris',
    star2Name: 'Sirius',
    azimuth: 0,
    intercept: 3.5,
    star2: {
      name: 'Sirius',
      trueHs: 32.75,
      ic: 1.5,
      dip: -3.0,
      altCorr: -1.5,
      declination: -16.72,
      gha: 99.15,
      azimuth: 215,
      intercept: 5.1
    }
  }
];

// Geometry constants used across components
export const SVG_W = 600;
export const SVG_H = 350;
export const HORIZON_Y = 210;

export const CHART_SIZE = 300;
export const CHART_PAD = 30;
export const GRID_CELLS = 6;

export interface StarPosition {
  x: number;
  y: number;
  size: number;
}

export interface PlotPoint {
  x: number;
  y: number;
}
