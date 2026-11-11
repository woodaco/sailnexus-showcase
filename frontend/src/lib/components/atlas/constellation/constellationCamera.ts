/**
 * Constellation Camera — planetarium mode.
 *
 * Camera orbits at tiny radius around origin, looking outward.
 * flyToStar smoothly animates camera position to face a world-space
 * target. OrbitControls handles drag-to-look.
 */

import * as THREE from 'three';
import { OrbitControls } from 'three/examples/jsm/controls/OrbitControls.js';
import gsap from 'gsap';

export interface CameraControls {
  controls: OrbitControls;
  dispose: () => void;
}

const ORBIT_RADIUS = 0.01;

export function createOrbitControls(
  camera: THREE.PerspectiveCamera,
  domElement: HTMLElement
): CameraControls {
  const controls = new OrbitControls(camera, domElement);
  controls.enableDamping = true;
  controls.dampingFactor = 0.05;
  controls.rotateSpeed = -0.3;
  controls.enableZoom = false;
  controls.enablePan = false;
  controls.minPolarAngle = 0.01;
  controls.maxPolarAngle = Math.PI - 0.01;
  controls.target.set(0, 0, 0);
  controls.minDistance = ORBIT_RADIUS;
  controls.maxDistance = ORBIT_RADIUS;

  return {
    controls,
    dispose: () => controls.dispose()
  };
}

/**
 * Smoothly rotate camera to look at a WORLD-SPACE target position.
 * Camera stays on a tiny orbit sphere around origin.
 */
export function flyToStar(
  camera: THREE.PerspectiveCamera,
  controls: OrbitControls,
  targetWorldPos: THREE.Vector3,
  duration: number = 0.8
): Promise<void> {
  return new Promise((resolve) => {
    // Camera goes to the OPPOSITE side of origin from target,
    // so OrbitControls (target=origin) makes it look toward the target
    const dir = targetWorldPos.clone().normalize();
    const destination = dir.clone().multiplyScalar(-ORBIT_RADIUS);

    const startPos = camera.position.clone();
    controls.enabled = false;

    gsap.to(
      { t: 0 },
      {
        t: 1,
        duration,
        ease: 'power2.inOut',
        onUpdate: function () {
          const t = this.targets()[0].t as number;
          camera.position.lerpVectors(startPos, destination, t);
          // Don't call controls.update() during animation — it fights the lerp
        },
        onComplete: () => {
          camera.position.copy(destination);
          controls.update(); // Sync OrbitControls state ONCE at end
          controls.enabled = true;
          resolve();
        }
      }
    );
  });
}

export function flyToConstellation(
  camera: THREE.PerspectiveCamera,
  controls: OrbitControls,
  centerWorldPos: THREE.Vector3,
  duration: number = 0.8
): Promise<void> {
  return flyToStar(camera, controls, centerWorldPos, duration);
}

export function frameBoundingGroup(
  camera: THREE.PerspectiveCamera,
  controls: OrbitControls,
  positions: THREE.Vector3[],
  duration: number = 0.6
): Promise<void> {
  if (positions.length === 0) return Promise.resolve();
  const centroid = new THREE.Vector3();
  for (const p of positions) centroid.add(p);
  centroid.divideScalar(positions.length);
  return flyToStar(camera, controls, centroid, duration);
}

export function handleKeyboardRotation(
  _controls: OrbitControls,
  _key: string
): void {
  // Handled by OrbitControls drag
}
