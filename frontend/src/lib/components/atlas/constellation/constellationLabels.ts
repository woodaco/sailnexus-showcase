/**
 * Constellation Labels — two-tier label system:
 *
 * Tier 1: Constellation name + pillar subtitle at each constellation center.
 *         Visible at medium distance (80–300 units).
 *
 * Tier 2: Individual star proper names for the brightest stars (mag ≤ 2.5).
 *         Visible only when zoomed in (20–120 units).
 */

import * as THREE from 'three';
import type { PillarDto } from '$lib/types/atlas';
import {
  CONSTELLATION_MAP,
  PILLAR_CONSTELLATIONS,
  celestialToXyz
} from './constellationData';
import type { Vec3 } from './constellationLayout';
import { SPHERE_RADIUS } from './constellationLayout';

// Tailwind class → CSS hex lookup

const TW_TO_HEX: Record<string, string> = {
  'from-ocean-500': '#0e7490', 'to-aqua-400': '#22d3ee',
  'from-ocean-600': '#0284c7', 'to-ocean-400': '#38bdf8',
  'from-ocean-700': '#0369a1', 'to-ocean-300': '#7dd3fc',
  'from-ocean-950': '#082f49', 'to-ocean-500': '#0ea5e9',
  'from-coral-500': '#f97316', 'to-sunset-400': '#fb923c',
  'from-coral-600': '#ea580c', 'to-coral-400': '#fb923c',
  'from-coral-400': '#fb923c', 'to-coral-300': '#fdba74',
  'from-aqua-500': '#06b6d4', 'from-aqua-400': '#22d3ee',
  'from-aqua-600': '#0891b2', 'to-aqua-200': '#a5f3fc',
  'to-aqua-300': '#67e8f9',
  'from-sunset-500': '#f59e0b', 'from-sunset-600': '#d97706',
  'to-sunset-300': '#fcd34d',
};

function twToHex(className: string): string {
  return TW_TO_HEX[className] ?? '#ffffff';
}

// Canvas texture generators

/**
 * Create a two-line label: large constellation name, smaller pillar subtitle.
 */
function createConstellationTexture(
  constellationName: string,
  pillarName: string,
  gradientFrom: string,
  gradientTo: string
): THREE.Texture {
  const canvas = document.createElement('canvas');
  const ctx = canvas.getContext('2d')!;

  const titleSize = 44;
  const subtitleSize = 22;
  const padding = 24;

  // Measure text
  ctx.font = `bold ${titleSize}px system-ui, -apple-system, sans-serif`;
  const titleWidth = ctx.measureText(constellationName.toUpperCase()).width;
  ctx.font = `${subtitleSize}px system-ui, -apple-system, sans-serif`;
  const subtitleWidth = ctx.measureText(pillarName).width;

  canvas.width = Math.ceil(Math.max(titleWidth, subtitleWidth)) + padding * 2;
  canvas.height = titleSize + subtitleSize + padding * 2 + 8;

  ctx.clearRect(0, 0, canvas.width, canvas.height);

  // Title: constellation name in gradient
  ctx.font = `bold ${titleSize}px system-ui, -apple-system, sans-serif`;
  const gradient = ctx.createLinearGradient(0, 0, canvas.width, 0);
  gradient.addColorStop(0, twToHex(gradientFrom));
  gradient.addColorStop(1, twToHex(gradientTo));
  ctx.fillStyle = gradient;
  ctx.textAlign = 'center';
  ctx.textBaseline = 'top';
  ctx.fillText(constellationName.toUpperCase(), canvas.width / 2, padding);

  // Subtitle: pillar name in muted white
  ctx.font = `${subtitleSize}px system-ui, -apple-system, sans-serif`;
  ctx.fillStyle = 'rgba(200, 210, 230, 0.7)';
  ctx.fillText(pillarName, canvas.width / 2, padding + titleSize + 8);

  const texture = new THREE.CanvasTexture(canvas);
  texture.minFilter = THREE.LinearFilter;
  texture.magFilter = THREE.LinearFilter;
  texture.needsUpdate = true;
  return texture;
}

/**
 * Create a small star name label.
 */
function createStarNameTexture(starName: string): THREE.Texture {
  const canvas = document.createElement('canvas');
  const ctx = canvas.getContext('2d')!;

  const fontSize = 28;
  ctx.font = `${fontSize}px system-ui, -apple-system, sans-serif`;
  const metrics = ctx.measureText(starName);

  canvas.width = Math.ceil(metrics.width) + 16;
  canvas.height = fontSize + 12;

  ctx.clearRect(0, 0, canvas.width, canvas.height);

  ctx.font = `${fontSize}px system-ui, -apple-system, sans-serif`;
  ctx.fillStyle = '#d4c8a0';
  ctx.textAlign = 'center';
  ctx.textBaseline = 'middle';
  ctx.fillText(starName, canvas.width / 2, canvas.height / 2);

  const texture = new THREE.CanvasTexture(canvas);
  texture.minFilter = THREE.LinearFilter;
  texture.magFilter = THREE.LinearFilter;
  texture.needsUpdate = true;
  return texture;
}

// Label sprite types

export interface PillarLabelSprite {
  pillarId: number;
  sprite: THREE.Sprite;
  /** 'constellation' for tier-1, 'star' for tier-2 */
  tier: 'constellation' | 'star';
  /** Star name (only for tier-2) */
  starName?: string;
}

// Build labels

/**
 * Create all label sprites: constellation center labels (tier 1) and
 * individual star name labels (tier 2) for bright stars.
 * Iterates over ALL 36 topic-level constellations.
 */
export function buildPillarLabels(
  pillars: PillarDto[],
  _centroids: Map<string, { position: Vec3 }>
): PillarLabelSprite[] {
  const result: PillarLabelSprite[] = [];

  const pillarBySlug = new Map(pillars.map((p) => [p.slug, p]));

  for (const [topicSlug, constellation] of Object.entries(CONSTELLATION_MAP)) {
    // Find parent pillar for gradient colors
    let parentPillar: PillarDto | undefined;
    for (const [pSlug, topicSlugs] of Object.entries(PILLAR_CONSTELLATIONS)) {
      if (topicSlugs.includes(topicSlug)) {
        parentPillar = pillarBySlug.get(pSlug);
        break;
      }
    }
    const gradFrom = parentPillar?.gradientFrom ?? 'from-ocean-500';
    const gradTo = parentPillar?.gradientTo ?? 'to-aqua-400';

    // Use the topic slug to derive a readable topic name for the subtitle
    const topicName = topicSlug.replace(/-/g, ' ').replace(/\b\w/g, (c) => c.toUpperCase());

    // Tier 1: Constellation name + topic name at center
    const centerPos = celestialToXyz(
      constellation.centerRa,
      constellation.centerDec,
      SPHERE_RADIUS
    );

    const constellationTexture = createConstellationTexture(
      constellation.name,
      topicName,
      gradFrom,
      gradTo
    );

    const constellationMaterial = new THREE.SpriteMaterial({
      map: constellationTexture,
      transparent: true,
      depthTest: false,
      sizeAttenuation: true,
      blending: THREE.AdditiveBlending
    });

    const constellationSprite = new THREE.Sprite(constellationMaterial);

    // Position slightly above the constellation center
    const len = Math.sqrt(
      centerPos.x * centerPos.x + centerPos.y * centerPos.y + centerPos.z * centerPos.z
    );
    const nudge = len > 0.01 ? 6 / len : 0;
    constellationSprite.position.set(
      centerPos.x * (1 + nudge),
      centerPos.y * (1 + nudge) + 4,
      centerPos.z * (1 + nudge)
    );

    // Scale
    const aspect = constellationTexture.image
      ? (constellationTexture.image as HTMLCanvasElement).width /
        (constellationTexture.image as HTMLCanvasElement).height
      : 4;
    constellationSprite.scale.set(16 * aspect / 3, 16 / 3, 1);

    result.push({
      pillarId: parentPillar?.id ?? 0,
      sprite: constellationSprite,
      tier: 'constellation'
    });

    // Tier 2: Star name labels for bright stars (mag ≤ 2.5)
    for (const star of constellation.stars) {
      if (!star.name || star.magnitude > 2.5) continue;

      const starPos = celestialToXyz(star.ra, star.dec, SPHERE_RADIUS);
      const starTexture = createStarNameTexture(star.name);

      const starMaterial = new THREE.SpriteMaterial({
        map: starTexture,
        transparent: true,
        depthTest: false,
        sizeAttenuation: true,
        blending: THREE.AdditiveBlending
      });

      const starSprite = new THREE.Sprite(starMaterial);

      // Position slightly offset from the star
      const sLen = Math.sqrt(
        starPos.x * starPos.x + starPos.y * starPos.y + starPos.z * starPos.z
      );
      const sNudge = sLen > 0.01 ? 3 / sLen : 0;
      starSprite.position.set(
        starPos.x * (1 + sNudge),
        starPos.y * (1 + sNudge) + 2.5,
        starPos.z * (1 + sNudge)
      );

      const sAspect = starTexture.image
        ? (starTexture.image as HTMLCanvasElement).width /
          (starTexture.image as HTMLCanvasElement).height
        : 3;
      starSprite.scale.set(6 * sAspect / 3, 6 / 3, 1);

      result.push({
        pillarId: parentPillar?.id ?? 0,
        sprite: starSprite,
        tier: 'star',
        starName: star.name
      });
    }
  }

  return result;
}

// Opacity updates

/**
 * Update label opacity based on camera distance.
 * Tier 1 (constellation names): visible 80–300 units.
 * Tier 2 (star names): visible 20–120 units.
 */
export function updateLabelOpacities(
  labels: PillarLabelSprite[],
  cameraPosition: THREE.Vector3
): void {
  for (const label of labels) {
    const dist = cameraPosition.distanceTo(label.sprite.position);

    // Planetarium mode: camera at (0,0,0), all labels at ~SPHERE_RADIUS.
    // Labels in front of camera are fully visible. Labels behind camera
    // (dist > SPHERE_RADIUS * 1.5 due to perspective) fade out.
    let opacity: number;
    if (label.tier === 'star') {
      // Star name labels: slightly transparent so they don't dominate
      opacity = dist < 120 ? 0.6 : Math.max(0, 0.6 - (dist - 120) / 80);
    } else {
      // Constellation labels: prominent when in view
      opacity = dist < 130 ? 0.85 : Math.max(0, 0.85 - (dist - 130) / 60);
    }

    (label.sprite.material as THREE.SpriteMaterial).opacity = opacity;
  }
}

// Cleanup

export function disposePillarLabels(labels: PillarLabelSprite[]): void {
  for (const label of labels) {
    const mat = label.sprite.material as THREE.SpriteMaterial;
    if (mat.map) mat.map.dispose();
    mat.dispose();
  }
}
