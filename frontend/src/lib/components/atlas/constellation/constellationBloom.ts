/**
 * Constellation Bloom — EffectComposer pipeline with UnrealBloomPass.
 *
 * The bloom threshold is set so bright pixels (mastered stars and fully
 * lit constellation edges) get the glow effect, while dim/unread stars
 * stay flat. This gives mastered entries and completed constellation
 * patterns a prominent visual pop.
 */

import * as THREE from 'three';
import { EffectComposer } from 'three/examples/jsm/postprocessing/EffectComposer.js';
import { RenderPass } from 'three/examples/jsm/postprocessing/RenderPass.js';
import { UnrealBloomPass } from 'three/examples/jsm/postprocessing/UnrealBloomPass.js';
import { OutputPass } from 'three/examples/jsm/postprocessing/OutputPass.js';

export interface BloomPipeline {
  composer: EffectComposer;
  bloomPass: UnrealBloomPass;
}

/**
 * Creates the EffectComposer with RenderPass + UnrealBloomPass + OutputPass.
 *
 * @param renderer  The WebGLRenderer (must have been created already)
 * @param scene     The scene to render
 * @param camera    The camera to render from
 * @param width     Viewport width
 * @param height    Viewport height
 */
export function createBloomPipeline(
  renderer: THREE.WebGLRenderer,
  scene: THREE.Scene,
  camera: THREE.PerspectiveCamera,
  width: number,
  height: number
): BloomPipeline {
  const composer = new EffectComposer(renderer);

  const renderPass = new RenderPass(scene, camera);
  composer.addPass(renderPass);

  const bloomPass = new UnrealBloomPass(
    new THREE.Vector2(width, height),
    0.7,   // strength — visible glow halos around all stars
    0.6,   // radius — wide soft bloom spread
    0.3    // threshold — ALL stars glow, not just mastered ones
  );
  composer.addPass(bloomPass);

  // OutputPass handles tone mapping + color space conversion.
  // The renderer must have toneMapping = NoToneMapping to avoid double-apply.
  const outputPass = new OutputPass();
  composer.addPass(outputPass);

  return { composer, bloomPass };
}

/**
 * Resize the composer's internal render targets.
 */
export function resizeBloomPipeline(
  pipeline: BloomPipeline,
  width: number,
  height: number
): void {
  pipeline.composer.setSize(width, height);
  pipeline.bloomPass.resolution.set(width, height);
}

/**
 * Dispose GPU resources held by the bloom pipeline.
 */
export function disposeBloomPipeline(pipeline: BloomPipeline): void {
  pipeline.composer.dispose();
}
