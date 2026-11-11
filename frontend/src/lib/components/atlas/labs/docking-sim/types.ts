/**
 * Docking Simulator Lab — shared types and constants.
 */

export const SVG_W = 700;
export const SVG_H = 500;
export const BOAT_LENGTH = 48;
export const BOAT_BEAM = 14;
export const MAX_THROTTLE = 1;
export const MAX_RUDDER = 30;
export const THROTTLE_STEP = 0.1;
export const RUDDER_STEP = 5;
export const MAX_SPEED = 3.5; // knots
export const DRAG_COEFF = 0.015;
export const RUDDER_EFFECT = 0.035;
export const WIND_DRIFT_COEFF = 0.0008;
export const PROP_WALK_COEFF = 0.4; // degrees/tick in reverse
export const SUCCESS_SPEED = 0.5;
export const SUCCESS_HEADING_TOL = 15;
export const MAX_BUMPS = 3;
export const BUMP_COOLDOWN = 800; // ms between bump detections

export interface DockSegment {
  x1: number;
  y1: number;
  x2: number;
  y2: number;
}

export interface DockRect {
  x: number;
  y: number;
  w: number;
  h: number;
  angle?: number;
}

export interface Point {
  x: number;
  y: number;
}

export interface MooredBoat {
  x: number;
  y: number;
  heading: number;
  length: number;
  beam: number;
}

export interface Target {
  x: number;
  y: number;
  w: number;
  h: number;
  heading: number;
}

export interface Scenario {
  name: string;
  description: string;
  tip: string;
  boat: { x: number; y: number; heading: number };
  wind: { angle: number; speed: number }; // angle = direction wind comes FROM (degrees, 0=north cw)
  target: Target;
  dockSegments: DockSegment[];
  dockRects: DockRect[];
  pilings: Point[];
  fenders: Point[];
  moored: MooredBoat[];
}

export interface WakeLine {
  x1: number;
  y1: number;
  x2: number;
  y2: number;
  opacity: number;
}

export interface WindArrow {
  x: number;
  y: number;
  angle: number;
}
