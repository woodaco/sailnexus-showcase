export type MarkType =
  | 'port-lateral'
  | 'starboard-lateral'
  | 'north-cardinal'
  | 'east-cardinal'
  | 'south-cardinal'
  | 'west-cardinal'
  | 'isolated-danger'
  | 'safe-water'
  | 'special';

export type BuoyShape = 'can' | 'conical' | 'pillar' | 'spherical';

export interface TopmarkDef {
  type:
    | 'cones-up'
    | 'cones-down'
    | 'cones-base'
    | 'cones-point'
    | 'sphere'
    | 'spheres'
    | 'x-shape'
    | 'can'
    | 'cone-up'
    | 'none';
  color: string;
}

export interface MarkDef {
  type: MarkType;
  label: string;
  shape: BuoyShape;
  bands: string[]; // colors top-to-bottom
  topmark: TopmarkDef;
  lightColor: string;
  lightPattern: string; // human-readable
  lightCode: number[]; // on/off durations in ms for one cycle
  description: string;
  memoryAid: string;
}

// Color constants
export const RED = '#dc2626';
export const GREEN = '#16a34a';
export const YELLOW = '#eab308';
export const BLACK = '#1e1e1e';
export const WHITE = '#f8fafc';
