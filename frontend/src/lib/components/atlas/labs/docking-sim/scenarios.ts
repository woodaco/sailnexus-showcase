/**
 * Docking Simulator Lab — three docking scenarios.
 */
import type { Scenario } from './types';

export const SCENARIOS: Scenario[] = [
  {
    name: 'Alongside (Lee Side)',
    description: 'Approach the dock on your port side. Wind from starboard pushes you onto the dock.',
    tip: 'Approach at 30-45 deg angle, use reverse to stop. The wind helps pin you.',
    boat: { x: 500, y: 370, heading: 270 },
    wind: { angle: 180, speed: 8 },
    target: { x: 140, y: 88, w: 120, h: 40, heading: 270 },
    dockSegments: [
      { x1: 50, y1: 70, x2: 380, y2: 70 },
      { x1: 50, y1: 70, x2: 50, y2: 130 },
      { x1: 380, y1: 70, x2: 380, y2: 130 },
    ],
    dockRects: [{ x: 50, y: 30, w: 330, h: 40, angle: 0 }],
    pilings: [
      { x: 60, y: 70 }, { x: 120, y: 70 }, { x: 180, y: 70 },
      { x: 240, y: 70 }, { x: 300, y: 70 }, { x: 370, y: 70 },
    ],
    fenders: [
      { x: 80, y: 73 }, { x: 140, y: 73 }, { x: 200, y: 73 },
      { x: 260, y: 73 }, { x: 340, y: 73 },
    ],
    moored: [
      { x: 310, y: 100, heading: 270, length: 44, beam: 12 },
    ],
  },
  {
    name: 'Stern-To (Med Moor)',
    description: 'Back into the slip between two moored boats. Anchor off the bow, reverse in.',
    tip: 'Line up, go slow astern. Prop walk kicks the stern to port -- anticipate it.',
    boat: { x: 350, y: 370, heading: 0 },
    wind: { angle: 270, speed: 6 },
    target: { x: 310, y: 68, w: 50, h: 60, heading: 180 },
    dockSegments: [
      { x1: 230, y1: 50, x2: 450, y2: 50 },
    ],
    dockRects: [{ x: 230, y: 10, w: 220, h: 40, angle: 0 }],
    pilings: [
      { x: 240, y: 50 }, { x: 290, y: 50 }, { x: 340, y: 50 },
      { x: 390, y: 50 }, { x: 440, y: 50 },
    ],
    fenders: [
      { x: 265, y: 53 }, { x: 335, y: 53 }, { x: 415, y: 53 },
    ],
    moored: [
      { x: 268, y: 95, heading: 180, length: 46, beam: 13 },
      { x: 408, y: 95, heading: 180, length: 46, beam: 13 },
    ],
  },
  {
    name: 'Alongside (Windward)',
    description: 'Dock with wind blowing you OFF the dock. Use a steeper approach angle.',
    tip: 'Come in at 45-60 deg. Get a bow line on fast before wind pushes you away.',
    boat: { x: 500, y: 380, heading: 315 },
    wind: { angle: 0, speed: 10 },
    target: { x: 140, y: 88, w: 120, h: 40, heading: 270 },
    dockSegments: [
      { x1: 50, y1: 70, x2: 380, y2: 70 },
      { x1: 50, y1: 70, x2: 50, y2: 130 },
      { x1: 380, y1: 70, x2: 380, y2: 130 },
    ],
    dockRects: [{ x: 50, y: 30, w: 330, h: 40, angle: 0 }],
    pilings: [
      { x: 60, y: 70 }, { x: 120, y: 70 }, { x: 180, y: 70 },
      { x: 240, y: 70 }, { x: 300, y: 70 }, { x: 370, y: 70 },
    ],
    fenders: [
      { x: 80, y: 73 }, { x: 140, y: 73 }, { x: 200, y: 73 },
      { x: 260, y: 73 }, { x: 340, y: 73 },
    ],
    moored: [
      { x: 310, y: 100, heading: 270, length: 44, beam: 12 },
    ],
  },
];
