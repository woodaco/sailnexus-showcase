/**
 * Constellation star field — single layer.
 *
 * Every star is a real astronomical star at its real position. Stars
 * with codex entries are brighter/larger; stars linking to constellation
 * articles are subtler. All stars use the circular glow texture.
 */

import * as THREE from 'three';
import { CodexEntryStateKind } from '$lib/types/atlas';
import type { StarPlacement } from './constellationLayout';

// Spectral colors

const SPECTRAL_COLORS: Record<string, THREE.Color> = {
  O: new THREE.Color(0x9bb0ff),
  B: new THREE.Color(0xaabfff),
  A: new THREE.Color(0xcad7ff),
  F: new THREE.Color(0xf8f7ff),
  G: new THREE.Color(0xfff4ea),
  K: new THREE.Color(0xffd2a1),
  M: new THREE.Color(0xffcc6f),
};

// Star glow texture

let _tex: THREE.Texture | null = null;

function getStarTexture(): THREE.Texture {
  if (_tex) return _tex;
  const size = 64;
  const canvas = document.createElement('canvas');
  canvas.width = size;
  canvas.height = size;
  const ctx = canvas.getContext('2d')!;
  const c = size / 2;
  const grad = ctx.createRadialGradient(c, c, 0, c, c, c);
  grad.addColorStop(0, 'rgba(255,255,255,1)');
  grad.addColorStop(0.2, 'rgba(255,255,255,0.8)');
  grad.addColorStop(0.5, 'rgba(255,255,255,0.3)');
  grad.addColorStop(1, 'rgba(255,255,255,0)');
  ctx.fillStyle = grad;
  ctx.fillRect(0, 0, size, size);
  _tex = new THREE.CanvasTexture(canvas);
  _tex.needsUpdate = true;
  return _tex;
}

// Star color computation

function computeStarColor(p: StarPlacement): THREE.Color {
  const spectral = SPECTRAL_COLORS[p.star.spectralClass] ?? SPECTRAL_COLORS['G'];

  if (!p.isChapter) {
    // Constellation article link — pure spectral color, slightly dimmed
    const brightness = Math.max(0.4, 0.8 - p.star.magnitude * 0.1);
    return spectral.clone().multiplyScalar(brightness);
  }

  // Chapter entry — blend spectral with state color
  const state = p.entry!.userState;
  let stateColor: THREE.Color;
  if (state === CodexEntryStateKind.Mastered) {
    stateColor = new THREE.Color(0xffe090);
  } else if (state === CodexEntryStateKind.Read) {
    stateColor = new THREE.Color(0xf5b070);
  } else if (state === CodexEntryStateKind.InProgress) {
    stateColor = new THREE.Color(0x99ccff);
  } else {
    stateColor = new THREE.Color(0x7090b8);
  }

  // Blend: 30% spectral + 70% state
  return spectral.clone().lerp(stateColor, 0.7).multiplyScalar(0.95);
}

// Build star field

export interface StarFieldResult {
  mesh: THREE.Points;
  originalColors: Float32Array;
}

export function buildStarField(placements: StarPlacement[]): StarFieldResult {
  const count = placements.length;
  const positions = new Float32Array(count * 3);
  const colors = new Float32Array(count * 3);

  for (const p of placements) {
    const i3 = p.index * 3;
    positions[i3] = p.position.x;
    positions[i3 + 1] = p.position.y;
    positions[i3 + 2] = p.position.z;

    const color = computeStarColor(p);
    colors[i3] = color.r;
    colors[i3 + 1] = color.g;
    colors[i3 + 2] = color.b;
  }

  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3));

  const material = new THREE.PointsMaterial({
    vertexColors: true,
    size: 4,
    sizeAttenuation: true,
    transparent: true,
    opacity: 0.95,
    map: getStarTexture(),
    blending: THREE.AdditiveBlending,
    depthWrite: false
  });

  const mesh = new THREE.Points(geometry, material);
  const originalColors = new Float32Array(colors.length);
  originalColors.set(colors);

  return { mesh, originalColors };
}

// Fade/restore

export function fadeStars(
  mesh: THREE.Points,
  placements: StarPlacement[],
  originalColors: Float32Array,
  matchFn: (p: StarPlacement) => boolean,
  dimFactor: number = 0.1
): void {
  const attr = mesh.geometry.getAttribute('color') as THREE.BufferAttribute;
  const arr = attr.array as Float32Array;
  for (const p of placements) {
    const b = p.index * 3;
    const m = matchFn(p) ? 1 : dimFactor;
    arr[b] = originalColors[b] * m;
    arr[b + 1] = originalColors[b + 1] * m;
    arr[b + 2] = originalColors[b + 2] * m;
  }
  attr.needsUpdate = true;
}

export function restoreStarColors(
  mesh: THREE.Points,
  originalColors: Float32Array
): void {
  const attr = mesh.geometry.getAttribute('color') as THREE.BufferAttribute;
  (attr.array as Float32Array).set(originalColors);
  attr.needsUpdate = true;
}

// Background stars

// ═══════════════════════════════════════════════════════════════════
// LAYER 3: CELESTIAL OBJECTS (Planets, standalone stars, DSOs)
// ═══════════════════════════════════════════════════════════════════

import type { CelestialObject } from './celestialObjects';
import { celestialObjectToXyz } from './celestialObjects';

export interface CelestialObjectFieldResult {
  mesh: THREE.Points;
  /** Lookup: point index → CelestialObject */
  lookup: CelestialObject[];
}

export function buildCelestialObjectField(
  objects: CelestialObject[]
): CelestialObjectFieldResult {
  const count = objects.length;
  const positions = new Float32Array(count * 3);
  const colors = new Float32Array(count * 3);

  for (let i = 0; i < count; i++) {
    const obj = objects[i];
    const pos = celestialObjectToXyz(obj);
    const i3 = i * 3;
    positions[i3] = pos.x;
    positions[i3 + 1] = pos.y;
    positions[i3 + 2] = pos.z;

    const hex = obj.color.replace('#', '');
    colors[i3] = parseInt(hex.substring(0, 2), 16) / 255;
    colors[i3 + 1] = parseInt(hex.substring(2, 4), 16) / 255;
    colors[i3 + 2] = parseInt(hex.substring(4, 6), 16) / 255;
  }

  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  geometry.setAttribute('color', new THREE.BufferAttribute(colors, 3));

  // Planets and DSOs — larger, distinctive, circular glow
  const material = new THREE.PointsMaterial({
    vertexColors: true,
    size: 5,
    sizeAttenuation: true,
    transparent: true,
    opacity: 0.95,
    map: getStarTexture(),
    blending: THREE.AdditiveBlending,
    depthWrite: false
  });

  return { mesh: new THREE.Points(geometry, material), lookup: [...objects] };
}

// Background stars

export function buildBackgroundStars(count: number = 1200): THREE.Points {
  const geometry = new THREE.BufferGeometry();
  const positions = new Float32Array(count * 3);
  for (let i = 0; i < count; i++) {
    const r = 200 + Math.random() * 300;
    const theta = Math.random() * Math.PI * 2;
    const phi = Math.acos(2 * Math.random() - 1);
    positions[i * 3] = r * Math.sin(phi) * Math.cos(theta);
    positions[i * 3 + 1] = r * Math.sin(phi) * Math.sin(theta);
    positions[i * 3 + 2] = r * Math.cos(phi);
  }
  geometry.setAttribute('position', new THREE.BufferAttribute(positions, 3));
  return new THREE.Points(geometry, new THREE.PointsMaterial({
    color: 0xc8d8f0, size: 0.6, sizeAttenuation: true,
    transparent: true, opacity: 0.5,
    blending: THREE.AdditiveBlending, depthWrite: false
  }));
}
