<script lang="ts">
  /**
   * The Constellation Atlas — real astronomical constellations mapped to
   * the 15 sailing knowledge pillars. Each pillar's codex entries are
   * positioned at the real celestial coordinates of its mapped
   * constellation's stars.
   *
   * Features:
   *  - 15 real IAU constellations with accurate star positions
   *  - Constellation stick-figure patterns that light up as you learn
   *  - Star sizes based on real apparent magnitude
   *  - Spectral-type colors blended with user progress state
   *  - Two-tier labels: constellation names + individual star names
   *  - Constellation completion tracking and celebration
   *  - Constellation info panel with mythology, navigation use, and facts
   *  - OrbitControls, fly-to camera, search, filter, bloom
   *  - Mobile 2D SVG fallback (< 768px viewport)
   */
  import { onMount, onDestroy } from 'svelte';
  import * as THREE from 'three';
  import { goto } from '$app/navigation';
  import { apiService } from '$lib/services/apiService';
  import type { ConstellationEntryDto, PillarDto } from '$lib/types/atlas';
  import { CodexEntryStateKind } from '$lib/types/atlas';
  import { Search, Eye, EyeOff, Sparkles } from '@lucide/svelte';

  // Module imports
  import {
    computeConstellationCentroids,
    layoutAllStars,
    SPHERE_RADIUS,
    type StarPlacement,
    type Vec3
  } from './constellation/constellationLayout';
  import {
    CONSTELLATION_MAP,
    CONSTELLATION_BY_IAU,
    PILLAR_CONSTELLATIONS,
    type ConstellationData
  } from './constellation/constellationData';
  import {
    computeAllCompletionStates,
    countCompletedConstellations,
    type ConstellationCompletionState
  } from './constellation/constellationCompletion';
  import {
    buildStarField,
    buildCelestialObjectField,
    buildBackgroundStars,
    fadeStars,
    restoreStarColors,
    type CelestialObjectFieldResult
  } from './constellation/constellationStarField';
  import {
    getAllCelestialObjects,
    type CelestialObject
  } from './constellation/celestialObjects';
  import {
    buildAllConstellationLines,
    disposeAllConstellationLines,
    type ConstellationLineGroup
  } from './constellation/constellationLines';
  import { buildPrerequisiteArcs } from './constellation/constellationArcs';
  // Labels disabled — Sprite canvas textures render as opaque rectangles
  import {
    createBloomPipeline,
    resizeBloomPipeline,
    disposeBloomPipeline,
    type BloomPipeline
  } from './constellation/constellationBloom';
  import {
    createOrbitControls,
    flyToStar,
    frameBoundingGroup,
    handleKeyboardRotation,
    type CameraControls
  } from './constellation/constellationCamera';
  import { getConstellationInfoByIau } from './constellation/constellationInfo';
  import { celestialToXyz } from './constellation/constellationData';
  import Constellation2dFallback from './constellation/Constellation2dFallback.svelte';

  // State ────────────────────────────────────────────��

  let container: HTMLDivElement | undefined = $state();
  let hoveredEntry = $state<ConstellationEntryDto | null>(null);
  let hoveredPlacement = $state<StarPlacement | null>(null);
  let mouseX = $state(0);
  let mouseY = $state(0);
  let loading = $state(true);
  let entries = $state<ConstellationEntryDto[]>([]);
  let pillars = $state<PillarDto[]>([]);
  let isMobile = $state(false);
  let navigating = $state(false);

  // Search / filter
  let searchQuery = $state('');
  let activePillarId = $state<number | null>(null);
  let searchInputEl: HTMLInputElement | undefined = $state();

  // Prerequisite arc toggle
  let showPrereqArcs = $state(false);

  // Geolocation
  let userLatitude = $state<number | null>(null);
  let userLongitude = $state<number | null>(null);
  let locationLabel = $state<string>('');

  // Three.js handles
  let renderer: THREE.WebGLRenderer | undefined;
  let scene: THREE.Scene | undefined;
  let camera: THREE.PerspectiveCamera | undefined;
  let raycaster: THREE.Raycaster | undefined;
  let starMesh: THREE.Points | undefined;
  let originalColors: Float32Array | undefined;
  let celestialObjField: CelestialObjectFieldResult | undefined;
  let hoveredCelestialObj = $state<CelestialObject | null>(null);
  let arcLines: THREE.LineSegments | null = null;
  let backgroundStars: THREE.Points | undefined;
  let bloomPipeline: BloomPipeline | undefined;
  let cameraControls: CameraControls | undefined;
  // Labels disabled — rendered as HTML overlay via filter chips + tooltips
  let constellationLineGroups: ConstellationLineGroup[] = [];
  let starPositions: StarPlacement[] = [];
  let completionStates: Map<string, ConstellationCompletionState> = new Map();
  /** Group containing all celestial objects — rotated for geolocation. */
  let skyGroup: THREE.Group | undefined;
  let rafId = 0;
  let animationStartTime = 0;

  /** HTML-projected constellation labels (computed each frame) */
  let htmlLabels = $state<{ name: string; topicName: string; x: number; y: number; visible: boolean }[]>([]);
  let starNameLabels = $state<{ name: string; x: number; y: number; visible: boolean }[]>([]);
  let celestialObjLabels = $state<{ name: string; color: string; x: number; y: number; visible: boolean }[]>([]);

  // Computed stats

  let statsRead = $derived(entries.filter((e) => e.userState >= CodexEntryStateKind.Read).length);
  let statsMastered = $derived(
    entries.filter((e) => e.userState === CodexEntryStateKind.Mastered).length
  );
  let statsTotal = $derived(entries.length);
  let completedCount = $derived(countCompletedConstellations(completionStates));

  // Active constellation info (when a pillar chip is selected).
  // Keyed on the pillar's primary constellation IAU code, which is seeded
  // on the backend (Pillar.ConstellationIauCode) and carried through to
  // the frontend PillarDto.
  let activeConstellationInfo = $derived.by(() => {
    if (activePillarId == null) return null;
    const pillar = pillars.find((p) => p.id === activePillarId);
    if (!pillar) return null;
    const info = getConstellationInfoByIau(pillar.constellationIauCode);
    if (!info) return null;
    const completion = completionStates.get(info.constellation.iauCode);
    return { pillar, ...info, completion: completion ?? null };
  });

  // Data loading

  async function loadData() {
    loading = true;
    try {
      const [pillarsResp, entriesResp] = await Promise.all([
        apiService.getAtlasPillars(),
        apiService.getAtlasConstellation()
      ]);
      if (pillarsResp.success && pillarsResp.data) pillars = pillarsResp.data;
      if (entriesResp.success && entriesResp.data) entries = entriesResp.data;
    } finally {
      loading = false;
    }
  }

  // Viewport detection

  function checkMobile() {
    isMobile = window.innerWidth < 768;
  }

  // Geolocation + sky rotation

  /**
   * Compute Greenwich Mean Sidereal Time in hours for the given Date.
   * Uses the IAU formula for GMST from Julian date.
   */
  function computeGMST(date: Date): number {
    const jd = date.getTime() / 86400000 + 2440587.5;
    const T = (jd - 2451545.0) / 36525.0;
    // GMST in degrees
    let gmst = 280.46061837 + 360.98564736629 * (jd - 2451545.0) +
               0.000387933 * T * T - T * T * T / 38710000.0;
    // Normalize to 0-360
    gmst = ((gmst % 360) + 360) % 360;
    // Convert to hours (0-24)
    return gmst / 15.0;
  }

  /**
   * Compute Local Sidereal Time in hours.
   */
  function computeLST(date: Date, longitudeDeg: number): number {
    const gmst = computeGMST(date);
    let lst = gmst + longitudeDeg / 15.0;
    return ((lst % 24) + 24) % 24;
  }

  /**
   * Apply geolocation-based rotation to the sky group so the view
   * matches what you'd see looking up from your location right now.
   *
   * - Rotate around Y by the Local Sidereal Time (which RA is overhead)
   * - Tilt around X by (90° - latitude) so the pole is at correct altitude
   */
  function applySkyRotation() {
    if (!skyGroup) return;

    const lat = userLatitude ?? 40; // Default: ~NYC latitude
    const lon = userLongitude ?? -74;

    const now = new Date();
    const lst = computeLST(now, lon);

    skyGroup.rotation.set(0, 0, 0);

    // 1. Rotate around Y-axis by LST (which RA is on the meridian)
    //    LST in hours → radians: LST * (π/12)
    //    Negative because RA increases eastward (counterclockwise from above)
    skyGroup.rotation.y = -lst * (Math.PI / 12);

    // 2. Tilt around X-axis to match observer latitude
    //    At lat 90° (north pole), the celestial pole is overhead (no tilt)
    //    At lat 0° (equator), the pole is on the horizon (90° tilt)
    skyGroup.rotation.x = -(Math.PI / 2 - lat * (Math.PI / 180));
  }

  /**
   * Request the user's location. Falls back to a default if denied.
   */
  async function requestGeolocation() {
    if (!navigator.geolocation) return;

    try {
      const pos = await new Promise<GeolocationPosition>((resolve, reject) => {
        navigator.geolocation.getCurrentPosition(resolve, reject, {
          enableHighAccuracy: false,
          timeout: 5000,
          maximumAge: 600000 // Cache for 10 minutes
        });
      });
      userLatitude = pos.coords.latitude;
      userLongitude = pos.coords.longitude;
      locationLabel = `${Math.abs(userLatitude).toFixed(1)}°${userLatitude >= 0 ? 'N' : 'S'}, ${Math.abs(userLongitude).toFixed(1)}°${userLongitude >= 0 ? 'E' : 'W'}`;
      applySkyRotation();
    } catch {
      // Permission denied or error — use defaults (no rotation applied)
      locationLabel = 'Default view';
    }
  }

  // Three.js scene construction

  function buildScene() {
    if (!container || isMobile) return;
    const width = container.clientWidth;
    const height = container.clientHeight;

    scene = new THREE.Scene();
    scene.background = new THREE.Color(0x030610);

    camera = new THREE.PerspectiveCamera(75, width / height, 0.1, 2000);
    // Planetarium mode: camera at tiny offset from origin.
    // OrbitControls orbits at radius 0.01 around the origin, looking outward.
    // Restore camera position from session if returning from an entry
    const savedCamPos = sessionStorage.getItem('constellation-cam-pos');
    if (savedCamPos) {
      try {
        const { x, y, z } = JSON.parse(savedCamPos);
        camera.position.set(x, y, z);
      } catch { camera.position.set(0, 0, -0.01); }
      sessionStorage.removeItem('constellation-cam-pos');
    } else {
      camera.position.set(0, 0, -0.01);
    }

    renderer = new THREE.WebGLRenderer({ antialias: true, alpha: false });
    renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
    renderer.setSize(width, height);
    // NoToneMapping — let the bloom OutputPass handle it to avoid double-darkening
    renderer.toneMapping = THREE.NoToneMapping;
    container.appendChild(renderer.domElement);

    raycaster = new THREE.Raycaster();

    cameraControls = createOrbitControls(camera, renderer.domElement);

    // Sky group — all celestial objects go in here so they can be
    // rotated together for geolocation-based sky positioning
    skyGroup = new THREE.Group();
    scene.add(skyGroup);

    backgroundStars = buildBackgroundStars(1200);
    skyGroup.add(backgroundStars);

    // Bloom disabled — EffectComposer creates a dark rectangle artifact
    // on some GPU/driver combos. Stars glow via AdditiveBlending instead.
    // bloomPipeline = createBloomPipeline(renderer, scene, camera, width, height);

    animationStartTime = performance.now();
    layoutStars();
  }

  function layoutStars() {
    if (!scene || !skyGroup) return;

    // Clean up previous objects from skyGroup
    if (starMesh) {
      skyGroup.remove(starMesh);
      starMesh.geometry.dispose();
      (starMesh.material as THREE.Material).dispose();
    }
    if (celestialObjField) {
      skyGroup.remove(celestialObjField.mesh);
      celestialObjField.mesh.geometry.dispose();
      (celestialObjField.mesh.material as THREE.Material).dispose();
      celestialObjField = undefined;
    }
    if (arcLines) {
      skyGroup.remove(arcLines);
      arcLines.geometry.dispose();
      (arcLines.material as THREE.Material).dispose();
      arcLines = null;
    }
    // (labels disabled)
    for (const g of constellationLineGroups) skyGroup.remove(g.lines);
    disposeAllConstellationLines(constellationLineGroups);
    constellationLineGroups = [];

    if (entries.length === 0) return;

    // Layout entries along constellation edge paths
    starPositions = layoutAllStars(entries, pillars);

    // Compute per-edge completion states
    completionStates = computeAllCompletionStates(starPositions, pillars);

    // Layer 1: Constellation line patterns (dim outlines that brighten with progress)
    constellationLineGroups = buildAllConstellationLines(pillars, completionStates);
    for (const g of constellationLineGroups) {
      skyGroup.add(g.lines);
    }

    const field = buildStarField(starPositions);
    starMesh = field.mesh;
    originalColors = field.originalColors;
    skyGroup.add(starMesh);

    // Layer: Celestial objects (planets, standalone stars, DSOs)
    const allCelestialObjects = getAllCelestialObjects(new Date());
    celestialObjField = buildCelestialObjectField(allCelestialObjects);
    skyGroup.add(celestialObjField.mesh);

    // Layer: Prerequisite arcs (hidden by default)
    const arcs = buildPrerequisiteArcs(starPositions);
    if (arcs) {
      arcLines = arcs;
      arcLines.visible = showPrereqArcs;
      skyGroup.add(arcLines);
    }

    // Labels disabled — Three.js Sprite canvas textures render as opaque
    // rectangles on this GPU/driver. Constellation names shown via HTML
    // overlay in the pillar filter chips and hover tooltips instead.

    applySkyRotation();
  }

  // Animation loop

  function animate() {
    if (!renderer || !scene || !camera) return;

    if (cameraControls) cameraControls.controls.update();

    // Project constellation labels to screen coordinates (HTML overlay)
    if (container && skyGroup) {
      const w = container.clientWidth;
      const h = container.clientHeight;
      const labels: typeof htmlLabels = [];
      for (const [topicSlug, constellation] of Object.entries(CONSTELLATION_MAP)) {
        const worldPos = new THREE.Vector3(
          celestialToXyz(constellation.centerRa, constellation.centerDec, SPHERE_RADIUS).x,
          celestialToXyz(constellation.centerRa, constellation.centerDec, SPHERE_RADIUS).y,
          celestialToXyz(constellation.centerRa, constellation.centerDec, SPHERE_RADIUS).z
        );
        skyGroup.localToWorld(worldPos);
        // Project to screen
        const projected = worldPos.project(camera);
        const x = (projected.x * 0.5 + 0.5) * w;
        const y = (-projected.y * 0.5 + 0.5) * h;
        // Only show if in front of camera (z < 1) and on screen
        const visible = projected.z < 1 && x > -50 && x < w + 50 && y > -50 && y < h + 50;
        const topicName = topicSlug.replace(/-/g, ' ').replace(/\b\w/g, c => c.toUpperCase());
        labels.push({ name: constellation.name, topicName, x, y, visible });
      }
      htmlLabels = labels;

      // Project bright star names (mag ≤ 1.5) to screen
      const sLabels: typeof starNameLabels = [];
      for (const c of Object.values(CONSTELLATION_MAP)) {
        for (const star of c.stars) {
          if (!star.name || star.magnitude > 1.5) continue;
          const sWorldPos = new THREE.Vector3(
            celestialToXyz(star.ra, star.dec, SPHERE_RADIUS).x,
            celestialToXyz(star.ra, star.dec, SPHERE_RADIUS).y,
            celestialToXyz(star.ra, star.dec, SPHERE_RADIUS).z
          );
          skyGroup.localToWorld(sWorldPos);
          const sp = sWorldPos.project(camera);
          const sx = (sp.x * 0.5 + 0.5) * w;
          const sy = (-sp.y * 0.5 + 0.5) * h;
          const sv = sp.z < 1 && sx > -50 && sx < w + 50 && sy > -50 && sy < h + 50;
          sLabels.push({ name: star.name, x: sx, y: sy - 12, visible: sv });
        }
      }
      starNameLabels = sLabels;

      // Project planet and DSO labels
      if (celestialObjField) {
        const pLabels: { name: string; color: string; x: number; y: number; visible: boolean }[] = [];
        for (const obj of celestialObjField.lookup) {
          // Show labels for planets and bright standalone stars
          if (obj.type === 'planet' || (obj.type === 'star' && obj.magnitude < 1.5)) {
            const oPos = new THREE.Vector3(
              celestialToXyz(obj.ra, obj.dec, SPHERE_RADIUS).x,
              celestialToXyz(obj.ra, obj.dec, SPHERE_RADIUS).y,
              celestialToXyz(obj.ra, obj.dec, SPHERE_RADIUS).z
            );
            skyGroup.localToWorld(oPos);
            const op = oPos.project(camera);
            const ox = (op.x * 0.5 + 0.5) * w;
            const oy = (-op.y * 0.5 + 0.5) * h;
            const ov = op.z < 1 && ox > -50 && ox < w + 50 && oy > -50 && oy < h + 50;
            pLabels.push({ name: obj.name, color: obj.color, x: ox, y: oy - 14, visible: ov });
          }
        }
        celestialObjLabels = pLabels;
      }
    }

    // Update constellation line pulse animations
    const elapsed = performance.now() - animationStartTime;
    for (const g of constellationLineGroups) {
      const state = completionStates.get(g.iauCode);
      if (state?.isComplete) {
        g.updateCompletion(state, elapsed);
      }
    }

    if (bloomPipeline) {
      bloomPipeline.composer.render();
    } else {
      renderer.render(scene, camera);
    }

    rafId = requestAnimationFrame(animate);
  }

  // Resize handler

  function handleResize() {
    checkMobile();
    if (isMobile) return;
    if (!container || !renderer || !camera) return;
    const width = container.clientWidth;
    const height = container.clientHeight;
    renderer.setSize(width, height);
    camera.aspect = width / height;
    camera.updateProjectionMatrix();
    if (bloomPipeline) {
      resizeBloomPipeline(bloomPipeline, width, height);
    }
  }

  // Interaction handlers

  /** Track hover state across both star layers */
  let hoveredMeshRef: THREE.Points | null = null;
  let hoveredPointIdx = -1;
  let savedHoverColor = [0, 0, 0];

  function restoreHoverHighlight() {
    if (hoveredMeshRef && hoveredPointIdx >= 0) {
      const attr = hoveredMeshRef.geometry.getAttribute('color') as THREE.BufferAttribute;
      const arr = attr.array as Float32Array;
      const b = hoveredPointIdx * 3;
      arr[b] = savedHoverColor[0];
      arr[b + 1] = savedHoverColor[1];
      arr[b + 2] = savedHoverColor[2];
      attr.needsUpdate = true;
    }
    hoveredMeshRef = null;
    hoveredPointIdx = -1;
  }

  function highlightPoint(mesh: THREE.Points, idx: number) {
    const attr = mesh.geometry.getAttribute('color') as THREE.BufferAttribute;
    const arr = attr.array as Float32Array;
    const b = idx * 3;
    // Save original color
    savedHoverColor = [arr[b], arr[b + 1], arr[b + 2]];
    // Set to bright white for maximum visibility
    arr[b] = 1.0;
    arr[b + 1] = 1.0;
    arr[b + 2] = 1.0;
    attr.needsUpdate = true;
    hoveredMeshRef = mesh;
    hoveredPointIdx = idx;
  }

  function handleMouseMove(ev: MouseEvent) {
    if (!container || !camera || !raycaster) return;
    const rect = container.getBoundingClientRect();
    mouseX = ev.clientX - rect.left;
    mouseY = ev.clientY - rect.top;
    const ndcX = (mouseX / rect.width) * 2 - 1;
    const ndcY = -(mouseY / rect.height) * 2 + 1;
    raycaster.setFromCamera(new THREE.Vector2(ndcX, ndcY), camera);

    // Un-highlight previous
    restoreHoverHighlight();

    // Raycast ALL interactive star layers
    raycaster.params.Points = { threshold: 2.0 };
    const targets = [starMesh, celestialObjField?.mesh].filter(Boolean) as THREE.Points[];
    const intersects = raycaster.intersectObjects(targets);

    if (intersects.length > 0 && typeof intersects[0].index === 'number') {
      const hit = intersects[0];
      const hitMesh = hit.object as THREE.Points;
      const idx = hit.index!;

      if (hitMesh === starMesh) {
        // Constellation star (chapter or constellation article)
        const found = starPositions.find((p) => p.index === idx);
        if (found) {
          hoveredEntry = found.entry;
          hoveredPlacement = found;
          hoveredCelestialObj = null;
          container.style.cursor = 'pointer';
          highlightPoint(starMesh, idx);
        }
      } else if (celestialObjField && hitMesh === celestialObjField.mesh) {
        // Celestial object (planet, standalone star, DSO)
        const obj = celestialObjField.lookup[idx];
        if (obj) {
          hoveredEntry = null;
          hoveredPlacement = null;
          hoveredCelestialObj = obj;
          container.style.cursor = 'pointer';
          highlightPoint(hitMesh, idx);
        }
      }
    } else {
      hoveredEntry = null;
      hoveredPlacement = null;
      hoveredCelestialObj = null;
      container.style.cursor = 'grab';
    }
  }

  async function handleClick() {
    // Save camera position before navigating away
    if (camera) {
      sessionStorage.setItem('constellation-cam-pos', JSON.stringify({
        x: camera.position.x, y: camera.position.y, z: camera.position.z
      }));
    }

    // Celestial object click (planet, standalone star, DSO)
    if (hoveredCelestialObj) {
      goto(`/app/atlas/entry/${hoveredCelestialObj.targetSlug}?from=constellation`);
      return;
    }

    if (navigating || !hoveredPlacement) return;
    if (!camera || !cameraControls || !skyGroup) return;

    navigating = true;
    const placement = hoveredPlacement;

    // Transform to world space (skyGroup may be rotated by geolocation)
    const worldPos = new THREE.Vector3(
      placement.position.x,
      placement.position.y,
      placement.position.z
    );
    skyGroup.localToWorld(worldPos);

    await flyToStar(camera, cameraControls.controls, worldPos, 0.6);

    // Navigate — every star has a targetSlug (chapter or constellation article)
    goto(`/app/atlas/entry/${placement.targetSlug}?from=constellation`);
  }

  function handleKeydown(e: KeyboardEvent) {
    if (document.activeElement === searchInputEl) return;

    if (e.key === 'Enter' && hoveredEntry) {
      handleClick();
      return;
    }

    if (cameraControls) {
      const navKeys = ['ArrowLeft', 'ArrowRight', 'ArrowUp', 'ArrowDown', '+', '=', '-'];
      if (navKeys.includes(e.key)) {
        e.preventDefault();
        handleKeyboardRotation(cameraControls.controls, e.key);
      }
    }
  }

  // Search / Filter

  function applyFilter(opts: { moveCamera?: boolean } = {}) {
    const moveCamera = opts.moveCamera ?? true;
    if (!starMesh || !originalColors) return;

    const hasSearch = searchQuery.length > 0;
    const hasPillar = activePillarId != null;

    if (!hasSearch && !hasPillar) {
      restoreStarColors(starMesh, originalColors);
      return;
    }

    const q = searchQuery.toLowerCase();

    const matchesStar = (p: StarPlacement): boolean => {
      if (hasPillar) {
        const pillar = pillars.find((pl) => pl.id === activePillarId);
        if (pillar) {
          const topicSlugs = PILLAR_CONSTELLATIONS[pillar.slug] ?? [];
          // Find which topic this star's constellation belongs to
          const matchesPillar = topicSlugs.some((ts) => {
            const c = CONSTELLATION_MAP[ts];
            return c && c.iauCode === p.constellationIau;
          });
          if (!matchesPillar) return false;
        }
      }
      if (hasSearch && p.entry) {
        return (
          p.entry.title.toLowerCase().includes(q) ||
          p.entry.slug.toLowerCase().includes(q) ||
          p.constellationName.toLowerCase().includes(q)
        );
      }
      if (hasSearch && !p.entry) {
        return p.constellationName.toLowerCase().includes(q) ||
               (p.star.name?.toLowerCase().includes(q) ?? false);
      }
      return true;
    };

    fadeStars(starMesh, starPositions, originalColors, matchesStar);

    const matchingPositions = starPositions
      .filter(matchesStar)
      .map((p) => new THREE.Vector3(p.position.x, p.position.y, p.position.z));

    const sg = skyGroup;
    if (moveCamera && matchingPositions.length >= 1 && camera && cameraControls && sg) {
      // Transform to world space
      const worldPositions = matchingPositions.map((p) => {
        const wp = p.clone();
        sg.localToWorld(wp);
        return wp;
      });
      if (worldPositions.length === 1) {
        flyToStar(camera, cameraControls.controls, worldPositions[0], 0.6);
      } else {
        frameBoundingGroup(camera, cameraControls.controls, worldPositions, 0.6);
      }
    }
  }

  function handleSearchInput() {
    applyFilter();
  }

  function togglePillarFilter(pillarId: number) {
    if (activePillarId === pillarId) {
      activePillarId = null;
      if (starMesh && originalColors) restoreStarColors(starMesh, originalColors);
      applyFilter({ moveCamera: false });
      return;
    }

    activePillarId = pillarId;

    // Fade stars for the new filter, but do NOT let applyFilter move the
    // camera — we fly to the pillar's primary constellation ourselves in
    // a single animation below.
    applyFilter({ moveCamera: false });

    // Fly to the primary constellation for this pillar, using the IAU code
    // seeded on the backend (Pillar.ConstellationIauCode). This is the
    // single source of truth for "which constellation is this pillar's".
    const pillar = pillars.find((p) => p.id === pillarId);
    if (!pillar || !pillar.constellationIauCode || !camera || !cameraControls || !skyGroup) return;

    const constellation = CONSTELLATION_BY_IAU[pillar.constellationIauCode];
    if (!constellation) return;

    const center = celestialToXyz(
      constellation.centerRa,
      constellation.centerDec,
      SPHERE_RADIUS
    );
    const worldPos = new THREE.Vector3(center.x, center.y, center.z);
    skyGroup.localToWorld(worldPos);
    flyToStar(camera, cameraControls.controls, worldPos, 0.9);
  }

  function clearFilters() {
    searchQuery = '';
    activePillarId = null;
    if (starMesh && originalColors) {
      restoreStarColors(starMesh, originalColors);
    }
  }

  function togglePrereqArcs() {
    showPrereqArcs = !showPrereqArcs;
    if (arcLines) arcLines.visible = showPrereqArcs;
  }

  // Tooltip helpers

  /** Get the constellation name for a placement */
  // Lifecycle

  onMount(async () => {
    checkMobile();

    await loadData();

    if (!isMobile) {
      buildScene();
      animate();
    }

    // Request geolocation to orient the sky to the user's real position
    requestGeolocation();

    window.addEventListener('resize', handleResize);
  });

  onDestroy(() => {
    if (rafId) cancelAnimationFrame(rafId);
    window.removeEventListener('resize', handleResize);

    if (cameraControls) cameraControls.dispose();
    if (bloomPipeline) disposeBloomPipeline(bloomPipeline);
    if (renderer) {
      renderer.dispose();
      renderer.domElement.remove();
    }
    if (starMesh) {
      starMesh.geometry.dispose();
      (starMesh.material as THREE.Material).dispose();
    }
    if (arcLines) {
      arcLines.geometry.dispose();
      (arcLines.material as THREE.Material).dispose();
    }
    if (backgroundStars) {
      backgroundStars.geometry.dispose();
      (backgroundStars.material as THREE.Material).dispose();
    }
    disposeAllConstellationLines(constellationLineGroups);
  });
</script>

<div class="relative w-full h-full">
  {#if loading}
    <div class="absolute inset-0 flex items-center justify-center text-white text-sm z-30">
      Plotting the constellations...
    </div>
  {:else if isMobile}
    <Constellation2dFallback
      {entries}
      {pillars}
      {searchQuery}
      {activePillarId}
      stats={{ read: statsRead, mastered: statsMastered, total: statsTotal }}
    />
  {:else}
    <!-- 3D WebGL canvas container -->
    <!-- svelte-ignore a11y_no_noninteractive_element_interactions -->
    <!-- svelte-ignore a11y_no_noninteractive_tabindex -->
    <div
      bind:this={container}
      class="w-full h-full cursor-grab"
      onmousemove={handleMouseMove}
      onclick={handleClick}
      onkeydown={handleKeydown}
      role="application"
      tabindex="0"
      aria-label="Constellation Atlas — interactive 3D celestial map of sailing knowledge. Use arrow keys to rotate, +/- to zoom."
    ></div>
  {/if}

  <!-- Search bar + pillar chips -->
  {#if !loading}
    <div class="absolute top-24 left-1/2 -translate-x-1/2 z-20 flex flex-col items-center gap-2.5 w-full max-w-3xl px-4">
      <div class="flex items-center gap-2 w-full max-w-lg">
        <div class="relative flex-1">
          <Search class="absolute left-3 top-1/2 -translate-y-1/2 w-4 h-4 text-neutral-400 pointer-events-none" />
          <input
            bind:this={searchInputEl}
            bind:value={searchQuery}
            oninput={handleSearchInput}
            type="search"
            placeholder="Search chapters..."
            aria-label="Search chapters"
            class="w-full pl-9 pr-3 py-2 rounded-xl bg-neutral-950/70 border border-white/10 backdrop-blur-md text-white text-sm placeholder-neutral-500 focus:outline-none focus:border-aqua-400/50 focus:ring-1 focus:ring-aqua-400/30"
          />
          {#if searchQuery.length > 0 || activePillarId != null}
            <button type="button"
              onclick={clearFilters}
              class="absolute right-2 top-1/2 -translate-y-1/2 text-neutral-500 hover:text-white text-xs px-1.5 py-0.5 rounded bg-white/10 hover:bg-white/20 transition-colors"
            >
              Clear
            </button>
          {/if}
        </div>
      </div>

      <!-- Pillar filter chips: pillar name on top, primary constellation underneath -->
      <div class="flex flex-wrap justify-center gap-1.5 max-w-full">
        {#each [...pillars].sort((a, b) => a.sortOrder - b.sortOrder) as pillar}
          {@const constellation = pillar.constellationIauCode
            ? CONSTELLATION_BY_IAU[pillar.constellationIauCode]
            : null}
          {@const active = activePillarId === pillar.id}
          <button type="button"
            onclick={() => togglePillarFilter(pillar.id)}
            class="px-2.5 py-1 rounded-lg text-center border backdrop-blur-sm transition-all duration-200 whitespace-nowrap {active
              ? 'border-white/40 text-white shadow-lg scale-[1.04]'
              : 'border-white/10 text-neutral-300 hover:border-white/25 hover:text-white hover:scale-[1.02]'}"
            style="background: linear-gradient(135deg, {pillar.gradientFrom}{active ? '55' : '1a'}, {pillar.gradientTo}{active ? '55' : '1a'});"
            title="{pillar.name}{constellation ? ` — ${constellation.name}` : ''}"
          >
            <div class="text-[10px] font-semibold leading-tight">
              {pillar.name}
            </div>
            {#if constellation}
              <div class="text-[8.5px] tracking-[0.08em] uppercase leading-tight opacity-70 mt-0.5">
                {constellation.name}
              </div>
            {/if}
          </button>
        {/each}
      </div>
    </div>
  {/if}

  <!-- HTML constellation name labels (projected from 3D) -->
  {#if !loading && !isMobile}
    {#each htmlLabels as label}
      {#if label.visible}
        <div
          class="pointer-events-none absolute z-10 text-center"
          style="left: {label.x}px; top: {label.y}px; transform: translate(-50%, -50%);"
        >
          <div class="text-[11px] font-bold tracking-wider text-cyan-400/70 uppercase">{label.name}</div>
          <div class="text-[8px] text-neutral-400/50">{label.topicName}</div>
        </div>
      {/if}
    {/each}
  {/if}

  <!-- Bright star name labels -->
  {#if !loading && !isMobile}
    {#each starNameLabels as sl}
      {#if sl.visible}
        <div
          class="pointer-events-none absolute z-5 text-center"
          style="left: {sl.x}px; top: {sl.y}px; transform: translate(-50%, 0);"
        >
          <div class="text-[9px] text-neutral-300/60 font-medium">{sl.name}</div>
        </div>
      {/if}
    {/each}
  {/if}

  <!-- Planet and celestial object labels -->
  {#if !loading && !isMobile}
    {#each celestialObjLabels as cl}
      {#if cl.visible}
        <div
          class="pointer-events-none absolute z-5 text-center"
          style="left: {cl.x}px; top: {cl.y}px; transform: translate(-50%, 0); color: {cl.color};"
        >
          <div class="text-[9px] font-semibold opacity-80">{cl.name}</div>
        </div>
      {/if}
    {/each}
  {/if}

  <!-- Hover tooltip (3D mode only) -->
  {#if hoveredPlacement && !isMobile}
    <div
      class="pointer-events-none absolute z-10 px-3 py-2 rounded-xl bg-neutral-950/90 border border-neutral-800 text-white shadow-2xl min-w-[200px]"
      style="left: {mouseX + 14}px; top: {mouseY + 14}px;"
    >
      <!-- Star name + constellation -->
      <div class="text-[10px] text-neutral-400 uppercase tracking-wider">
        {hoveredPlacement.star.name ?? hoveredPlacement.star.designation}
        · {hoveredPlacement.constellationName}
        · mag {hoveredPlacement.star.magnitude.toFixed(1)}
      </div>

      {#if hoveredPlacement.isChapter && hoveredPlacement.entry}
        <!-- Chapter info -->
        <div class="text-sm font-semibold maritime-font mt-0.5">{hoveredPlacement.entry.title}</div>
        <div class="text-xs text-neutral-400 mt-0.5">
          {hoveredPlacement.entry.pillarSlug.replace(/-/g, ' ')}
          · Tier {hoveredPlacement.entry.difficulty}
          · {hoveredPlacement.entry.estimatedMinutes} min
        </div>
        <div class="text-[10px] mt-1 uppercase tracking-wider {hoveredPlacement.entry.userState === CodexEntryStateKind.Mastered ? 'text-yellow-300' : hoveredPlacement.entry.userState === CodexEntryStateKind.Read ? 'text-amber-300' : hoveredPlacement.entry.userState === CodexEntryStateKind.InProgress ? 'text-blue-300' : 'text-neutral-500'}">
          {hoveredPlacement.entry.userState === CodexEntryStateKind.Mastered ? 'Mastered'
            : hoveredPlacement.entry.userState === CodexEntryStateKind.Read ? 'Read'
            : hoveredPlacement.entry.userState === CodexEntryStateKind.InProgress ? 'In Progress'
            : 'Unread'}
        </div>
      {:else}
        <!-- Constellation article link -->
        <div class="text-sm font-semibold maritime-font mt-0.5">{hoveredPlacement.constellationName}</div>
        <div class="text-xs text-neutral-400 mt-0.5">Learn about this constellation</div>
      {/if}

      <div class="text-[10px] text-aqua-300 mt-1 uppercase tracking-wider">
        Click to open
      </div>
    </div>
  {/if}

  <!-- Celestial object hover tooltip (planets, standalone stars, DSOs) -->
  {#if hoveredCelestialObj && !hoveredPlacement && !isMobile}
    <div
      class="pointer-events-none absolute z-10 px-3 py-2 rounded-xl bg-neutral-950/90 border border-neutral-700 text-white shadow-2xl min-w-[180px]"
      style="left: {mouseX + 14}px; top: {mouseY + 14}px;"
    >
      <div class="text-[10px] uppercase tracking-wider" style="color: {hoveredCelestialObj.color}">
        {hoveredCelestialObj.type === 'planet' ? 'Planet' : hoveredCelestialObj.type === 'dso' ? 'Deep-Sky Object' : 'Star'}
      </div>
      <div class="text-sm font-semibold">{hoveredCelestialObj.name}</div>
      {#if hoveredCelestialObj.designation}
        <div class="text-[10px] text-neutral-400">{hoveredCelestialObj.designation} · mag {hoveredCelestialObj.magnitude.toFixed(1)}</div>
      {/if}
      <div class="text-xs text-neutral-300 mt-0.5">{hoveredCelestialObj.description}</div>
      <div class="text-[10px] text-aqua-300 mt-1 uppercase tracking-wider">Click to learn more</div>
    </div>
  {/if}

  <!-- Legend + stats panel (bottom-left) -->
  {#if !loading}
    <div class="absolute bottom-4 left-4 z-20 px-4 py-3 rounded-xl bg-neutral-950/70 border border-white/10 backdrop-blur-md text-white text-xs space-y-2 max-w-xs">
      <div class="flex items-center gap-2 font-semibold text-sm">
        <Sparkles class="w-4 h-4 text-aqua-400" />
        The Constellation Atlas
      </div>
      <div class="space-y-1 text-neutral-300">
        <div class="flex items-center gap-2">
          <span class="w-2 h-2 rounded-full bg-[#3c5a8a]"></span>
          <span>Unread — waiting</span>
        </div>
        <div class="flex items-center gap-2">
          <span class="w-2 h-2 rounded-full bg-[#8cb8ff]"></span>
          <span>In Progress — cool blue</span>
        </div>
        <div class="flex items-center gap-2">
          <span class="w-2 h-2 rounded-full bg-[#f5a55a]"></span>
          <span>Read — warm amber</span>
        </div>
        <div class="flex items-center gap-2">
          <span class="w-2.5 h-2.5 rounded-full bg-[#ffd27a] shadow-[0_0_6px_#ffd27a]"></span>
          <span>Mastered — glowing gold</span>
        </div>
      </div>

      <!-- Constellation completion -->
      <div class="border-t border-white/10 pt-2 mt-2 text-neutral-400 space-y-0.5">
        <div>{completedCount} / 36 constellations traced</div>
        <div>{statsRead} / {statsTotal} chapters read</div>
        <div>{statsMastered} mastered</div>
        {#if locationLabel}
          <div class="text-neutral-500 text-[10px] mt-1">Sky from {locationLabel}</div>
        {/if}
      </div>

      <!-- Controls hint -->
      <div class="border-t border-white/10 pt-2 mt-2 text-neutral-500 space-y-0.5">
        <div>Drag to rotate · Scroll to zoom · Right-click to pan</div>
        <div>Arrow keys to move · Click a star to fly & open</div>
      </div>

      <!-- Toggles -->
      <div class="border-t border-white/10 pt-2 mt-2 flex flex-col gap-1.5">
        <button type="button"
          onclick={togglePrereqArcs}
          class="flex items-center gap-2 text-neutral-400 hover:text-white transition-colors"
        >
          {#if showPrereqArcs}
            <Eye class="w-3.5 h-3.5" />
            <span>Prerequisite arcs visible</span>
          {:else}
            <EyeOff class="w-3.5 h-3.5" />
            <span>Prerequisite arcs hidden</span>
          {/if}
        </button>
      </div>
    </div>
  {/if}

  <!-- Constellation info panel (bottom-right, when a pillar is selected) -->
  {#if activeConstellationInfo && !isMobile}
    {@const { pillar, constellation, facts, completion } = activeConstellationInfo}
    {@const completionPct = completion
      ? (completion.completedEntries / Math.max(completion.totalEntries, 1)) * 100
      : 0}
    <div class="absolute bottom-4 right-4 z-20 w-[22rem] rounded-2xl border border-white/10 bg-neutral-950/85 backdrop-blur-md text-white overflow-hidden shadow-2xl">
      <!-- Pillar header with gradient -->
      <div
        class="px-4 py-3 border-b border-white/10"
        style="background: linear-gradient(135deg, {pillar.gradientFrom}66, {pillar.gradientTo}66);"
      >
        <div class="text-[9px] uppercase tracking-[0.18em] text-white/70 font-semibold">Pillar</div>
        <div class="text-lg font-bold maritime-font leading-tight mt-0.5">{pillar.name}</div>
        {#if pillar.tagline}
          <div class="text-[11px] text-white/80 leading-snug mt-1">{pillar.tagline}</div>
        {/if}
      </div>

      <!-- Constellation body -->
      <div class="px-4 py-3 space-y-2.5">
        <div class="flex items-baseline gap-2">
          <Sparkles class="w-4 h-4 text-aqua-300 shrink-0 self-center" />
          <div class="flex-1">
            <div class="text-base font-bold maritime-font leading-tight">{constellation.name}</div>
            <div class="text-[10px] text-neutral-400 italic">{constellation.genitive}</div>
          </div>
          <div class="text-[9px] uppercase tracking-wider text-neutral-500 font-semibold">
            Constellation
          </div>
        </div>

        {#if completion}
          <div class="space-y-1">
            <div class="flex justify-between items-center text-[10px] text-neutral-400">
              <span>
                <span class="text-white font-semibold">{completion.completedEntries}</span>
                / {completion.totalEntries} chapters
              </span>
              {#if completion.isComplete}
                <span class="text-yellow-300 font-semibold uppercase tracking-wider">Complete</span>
              {/if}
            </div>
            <div class="h-1 rounded-full bg-white/10 overflow-hidden">
              <div
                class="h-full rounded-full transition-all duration-500"
                style="width: {completionPct}%; background: linear-gradient(90deg, {pillar.gradientFrom}, {pillar.gradientTo});"
              ></div>
            </div>
          </div>
        {/if}

        <div class="text-xs text-neutral-300 leading-relaxed border-t border-white/10 pt-2.5">
          {constellation.mythology}
        </div>

        <div class="text-xs text-aqua-300/90 leading-relaxed">
          {constellation.navigationUse}
        </div>

        <div class="flex gap-3 text-[10px] text-neutral-500">
          <span>Best: {constellation.bestSeason}</span>
          <span>
            {constellation.hemisphere === 'both'
              ? 'Both hemispheres'
              : constellation.hemisphere === 'northern'
                ? 'Northern sky'
                : 'Southern sky'}
          </span>
        </div>

        {#if facts.length > 0}
          <div class="border-t border-white/10 pt-2.5 space-y-1.5">
            {#each facts.slice(0, 2) as fact}
              <div class="text-[10px] text-neutral-400 leading-relaxed flex gap-1.5">
                <span class="text-aqua-400/70 shrink-0">✦</span>
                <span>{fact.fact}</span>
              </div>
            {/each}
          </div>
        {/if}
      </div>
    </div>
  {/if}
</div>
