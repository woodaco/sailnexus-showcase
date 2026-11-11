import type { AnchorInfo, BottomType, Scenario } from './types';

export const ANCHORS: AnchorInfo[] = [
  { id: 'danforth', name: 'Danforth', description: 'Excellent in sand/mud. Poor in rock/grass. Light. Cannot reset after dragging.', ratings: { sand: 5, mud: 4, rock: 1, grass: 1 } },
  { id: 'cqr', name: 'CQR/Plow', description: 'Good all-around. Best in sand/mud. Moderate in rock. Heavy.', ratings: { sand: 4, mud: 4, rock: 3, grass: 2 } },
  { id: 'bruce', name: 'Bruce/Claw', description: 'Good all-around. Best in rock. Moderate in mud. Resets well after veering.', ratings: { sand: 3, mud: 3, rock: 4, grass: 2 } },
  { id: 'rocna', name: 'Rocna', description: 'Excellent in all bottoms. Quick set. Roll bar prevents inversion.', ratings: { sand: 5, mud: 5, rock: 4, grass: 3 } },
  { id: 'fortress', name: 'Fortress', description: 'Exceptional in mud/sand (adjustable fluke angle). Useless in rock. Very light.', ratings: { sand: 5, mud: 5, rock: 0, grass: 0 } }
];

export const SCENARIOS: Scenario[] = [
  { id: 1, name: 'Sand Bottom, Calm', bottom: 'sand', windSpeed: 8, depth: 4, description: 'Easy conditions. Sandy bottom in a protected cove. Light breeze. Any anchor works with adequate scope.', minScope: 5, bestAnchors: ['danforth', 'rocna', 'fortress'], acceptableAnchors: ['danforth', 'cqr', 'bruce', 'rocna', 'fortress'], chainPreferred: false },
  { id: 2, name: 'Mud Bottom, 15kt Wind', bottom: 'mud', windSpeed: 15, depth: 5, description: 'Moderate conditions. Thick mud bottom. CQR/plow and Rocna excel. Danforth works but may drag in thick mud. Scope 7:1 needed.', minScope: 7, bestAnchors: ['cqr', 'rocna', 'fortress'], acceptableAnchors: ['cqr', 'rocna', 'fortress', 'danforth'], chainPreferred: false },
  { id: 3, name: 'Rock/Sand Mix, 20kt Gusts', bottom: 'rock', windSpeed: 20, depth: 6, description: 'Tricky mixed bottom. Bruce/claw anchors grip well on rock. Need 7:1+ scope. Must set the anchor firmly.', minScope: 7, bestAnchors: ['bruce', 'rocna'], acceptableAnchors: ['bruce', 'rocna', 'cqr'], chainPreferred: true },
  { id: 4, name: 'Grass Bottom, 30kt Storm', bottom: 'grass', windSpeed: 30, depth: 7, description: 'Hardest scenario. Grass resists penetration. Heavy anchors needed. Scope 10:1. Chain preferred for catenary.', minScope: 10, bestAnchors: ['rocna'], acceptableAnchors: ['rocna', 'cqr', 'bruce'], chainPreferred: true }
];

export const BOTTOM_COLORS: Record<BottomType, { fill: string; accent: string; label: string }> = {
  sand: { fill: '#c2a54f', accent: '#d4b85c', label: 'Sand' },
  mud: { fill: '#4a3728', accent: '#5c4636', label: 'Mud' },
  rock: { fill: '#6b7280', accent: '#9ca3af', label: 'Rock' },
  grass: { fill: '#2d5a3d', accent: '#3d7a52', label: 'Grass' }
};

/** Bow roller height above waterline in meters (typical cruising sailboat) */
export const BOW_ROLLER_HEIGHT = 1.5;
