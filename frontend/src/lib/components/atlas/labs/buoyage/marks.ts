import type { BuoyShape, MarkDef, MarkType } from './types';
import { RED, GREEN, YELLOW, BLACK, WHITE } from './types';

// IALA Region A
const MARKS_REGION_A: MarkDef[] = [
  {
    type: 'port-lateral',
    label: 'Port Lateral',
    shape: 'can',
    bands: [RED],
    topmark: { type: 'can', color: RED },
    lightColor: RED,
    lightPattern: 'Fl R (single flash red)',
    lightCode: [300, 2700],
    description: 'Red can/pillar marking the port (left) side of the channel when entering from seaward.',
    memoryAid: 'IALA A: Red to port (left) when returning from sea.'
  },
  {
    type: 'starboard-lateral',
    label: 'Starboard Lateral',
    shape: 'conical',
    bands: [GREEN],
    topmark: { type: 'cone-up', color: GREEN },
    lightColor: GREEN,
    lightPattern: 'Fl G (single flash green)',
    lightCode: [300, 2700],
    description: 'Green conical buoy marking the starboard (right) side of the channel when entering from seaward.',
    memoryAid: 'IALA A: Green to starboard (right) when returning from sea.'
  },
  {
    type: 'north-cardinal',
    label: 'North Cardinal',
    shape: 'pillar',
    bands: [BLACK, YELLOW],
    topmark: { type: 'cones-up', color: BLACK },
    lightColor: WHITE,
    lightPattern: 'VQ or Q (continuous quick flashing)',
    lightCode: [150, 150],
    description: 'Black over yellow. Pass to the NORTH of the hazard. Continuous quick or very quick white flashing.',
    memoryAid: "Both cones point UP = North. Light: continuous = 12 o'clock on the clock face."
  },
  {
    type: 'east-cardinal',
    label: 'East Cardinal',
    shape: 'pillar',
    bands: [BLACK, YELLOW, BLACK],
    topmark: { type: 'cones-base', color: BLACK },
    lightColor: WHITE,
    lightPattern: 'VQ(3) or Q(3) every 5s/10s',
    lightCode: [150, 150, 150, 150, 150, 4250],
    description: 'Black-yellow-black. Pass to the EAST of the hazard. 3 quick flashes then pause.',
    memoryAid: "Cones base-to-base = egg shape = East. 3 flashes = 3 o'clock."
  },
  {
    type: 'south-cardinal',
    label: 'South Cardinal',
    shape: 'pillar',
    bands: [YELLOW, BLACK],
    topmark: { type: 'cones-down', color: BLACK },
    lightColor: WHITE,
    lightPattern: 'VQ(6)+LFl or Q(6)+LFl every 10s/15s',
    lightCode: [150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 2000, 6200],
    description: 'Yellow over black. Pass to the SOUTH of the hazard. 6 quick flashes + 1 long flash.',
    memoryAid: "Both cones point DOWN = South. 6 flashes = 6 o'clock."
  },
  {
    type: 'west-cardinal',
    label: 'West Cardinal',
    shape: 'pillar',
    bands: [YELLOW, BLACK, YELLOW],
    topmark: { type: 'cones-point', color: BLACK },
    lightColor: WHITE,
    lightPattern: 'VQ(9) or Q(9) every 10s/15s',
    lightCode: [150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 150, 7450],
    description: 'Yellow-black-yellow. Pass to the WEST of the hazard. 9 quick flashes then pause.',
    memoryAid: "Cones point-to-point = wine glass/waist = West. 9 flashes = 9 o'clock."
  },
  {
    type: 'isolated-danger',
    label: 'Isolated Danger',
    shape: 'pillar',
    bands: [BLACK, RED, BLACK],
    topmark: { type: 'spheres', color: BLACK },
    lightColor: WHITE,
    lightPattern: 'Fl(2) white (group of 2 flashes)',
    lightCode: [250, 250, 250, 4250],
    description: 'Black with red horizontal band. Marks an isolated danger with navigable water around it. Two black spheres on top.',
    memoryAid: '2 spheres on top, 2 flashes. Black body with red band = danger.'
  },
  {
    type: 'safe-water',
    label: 'Safe Water',
    shape: 'spherical',
    bands: [RED, WHITE, RED, WHITE, RED],
    topmark: { type: 'sphere', color: RED },
    lightColor: WHITE,
    lightPattern: 'Iso or Oc or LFl 10s or Mo(A) white',
    lightCode: [1000, 1000],
    description: 'Red and white vertical stripes. Marks safe navigable water (mid-channel, fairway approach). Red sphere topmark.',
    memoryAid: 'Vertical red/white stripes = safe water all around. Single red sphere on top.'
  },
  {
    type: 'special',
    label: 'Special Mark',
    shape: 'can',
    bands: [YELLOW],
    topmark: { type: 'x-shape', color: YELLOW },
    lightColor: YELLOW,
    lightPattern: 'Fl Y (yellow flash, any rhythm)',
    lightCode: [400, 2600],
    description: 'All yellow with X-shaped topmark. Marks cables, military areas, recreation zones, or other special areas.',
    memoryAid: 'Yellow = special/caution. X marks the spot.'
  }
];

// Region B: swap lateral colors only — shapes stay with the side (can = port, cone = starboard)
export function getMarksForRegion(region: 'A' | 'B'): MarkDef[] {
  if (region === 'A') return MARKS_REGION_A;
  return MARKS_REGION_A.map((m) => {
    if (m.type === 'port-lateral') {
      return {
        ...m,
        shape: 'can' as BuoyShape,
        bands: [GREEN],
        topmark: { type: 'can' as const, color: GREEN },
        lightColor: GREEN,
        lightPattern: 'Fl G (single flash green)',
        description: 'Green can buoy marking the port (left) side of the channel when entering from seaward (IALA Region B).',
        memoryAid: 'IALA B (Americas): Green to port (left). "Red Right Returning" = red is starboard.'
      };
    }
    if (m.type === 'starboard-lateral') {
      return {
        ...m,
        shape: 'conical' as BuoyShape,
        bands: [RED],
        topmark: { type: 'cone-up' as const, color: RED },
        lightColor: RED,
        lightPattern: 'Fl R (single flash red)',
        description: 'Red conical buoy marking the starboard (right) side of the channel when entering from seaward (IALA Region B).',
        memoryAid: 'IALA B (Americas): "Red Right Returning" = red conical to starboard when entering harbor.'
      };
    }
    return m;
  });
}

export const ANSWER_OPTIONS: { type: MarkType; label: string }[] = [
  { type: 'port-lateral', label: 'Port Lateral' },
  { type: 'starboard-lateral', label: 'Starboard Lateral' },
  { type: 'north-cardinal', label: 'N Cardinal' },
  { type: 'east-cardinal', label: 'E Cardinal' },
  { type: 'south-cardinal', label: 'S Cardinal' },
  { type: 'west-cardinal', label: 'W Cardinal' },
  { type: 'isolated-danger', label: 'Isolated Danger' },
  { type: 'safe-water', label: 'Safe Water' },
  { type: 'special', label: 'Special' }
];
