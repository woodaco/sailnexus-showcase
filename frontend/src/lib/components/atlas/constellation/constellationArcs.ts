/**
 * Constellation Arcs — prerequisite edge LineSegments builder.
 *
 * These are now SECONDARY visual elements (constellation stick-figure
 * lines are primary). Prerequisite arcs are drawn as faint curved lines
 * to visually distinguish them from the straight constellation patterns.
 *
 * Default: hidden. Toggled via legend panel.
 */

import * as THREE from 'three';
import type { StarPlacement } from './constellationLayout';

/**
 * Build a single LineSegments object for all prerequisite edges.
 * Returns null if there are no edges.
 *
 * Lines use a muted color and low opacity so they don't compete with
 * the constellation stick-figure patterns.
 */
export function buildPrerequisiteArcs(
  placements: StarPlacement[]
): THREE.LineSegments | null {
  const slugToPos = new Map<string, { x: number; y: number; z: number }>();
  for (const p of placements) {
    if (p.entry) slugToPos.set(p.entry.slug, p.position);
  }

  const vertices: number[] = [];
  const colors: number[] = [];
  const arcColor = new THREE.Color(0x2a4a6a);

  for (const p of placements) {
    if (!p.entry) continue;
    for (const prereqSlug of p.entry.prerequisiteSlugs) {
      const from = slugToPos.get(prereqSlug);
      if (!from) continue;

      // Add a midpoint offset for a slight curve effect (3-point polyline)
      const midX = (from.x + p.position.x) / 2;
      const midY = (from.y + p.position.y) / 2;
      const midZ = (from.z + p.position.z) / 2;

      // Offset midpoint perpendicular to the line (outward from sphere center)
      const len = Math.sqrt(midX * midX + midY * midY + midZ * midZ);
      const offsetScale = len > 0.01 ? 2.0 / len : 0;
      const curvedMidX = midX * (1 + offsetScale);
      const curvedMidY = midY * (1 + offsetScale);
      const curvedMidZ = midZ * (1 + offsetScale);

      // First segment: from → curved midpoint
      vertices.push(from.x, from.y, from.z);
      vertices.push(curvedMidX, curvedMidY, curvedMidZ);
      colors.push(arcColor.r * 0.3, arcColor.g * 0.3, arcColor.b * 0.3);
      colors.push(arcColor.r * 0.6, arcColor.g * 0.6, arcColor.b * 0.6);

      // Second segment: curved midpoint → to
      vertices.push(curvedMidX, curvedMidY, curvedMidZ);
      vertices.push(p.position.x, p.position.y, p.position.z);
      colors.push(arcColor.r * 0.6, arcColor.g * 0.6, arcColor.b * 0.6);
      colors.push(arcColor.r, arcColor.g, arcColor.b);
    }
  }

  if (vertices.length === 0) return null;

  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute('position', new THREE.Float32BufferAttribute(vertices, 3));
  geometry.setAttribute('color', new THREE.Float32BufferAttribute(colors, 3));

  const material = new THREE.LineBasicMaterial({
    vertexColors: true,
    transparent: true,
    opacity: 0.15
  });

  return new THREE.LineSegments(geometry, material);
}
