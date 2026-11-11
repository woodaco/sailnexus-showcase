<script lang="ts">
  /**
   * Docking Simulator Lab — coordinator.
   *
   * Top-down harbor view where the user drives a boat into a dock slip
   * using keyboard or on-screen controls. Wind and current affect movement.
   * Three docking scenarios to master: alongside lee, stern-to (Med moor),
   * and alongside windward.
   *
   * Pure SVG visuals. requestAnimationFrame game loop. Realistic simplified
   * 2D physics: momentum, prop walk, wind drift, rudder authority
   * proportional to speed.
   *
   * Owns: scenario state, physics integration loop, keyboard handler,
   * derived display values. Sub-components in `./docking-sim/` render the
   * harbor SVG, control panel, instruments, and scenario checklist.
   */
  import { onMount, onDestroy } from 'svelte';
  import { fade, fly } from 'svelte/transition';
  import {
    Anchor,
    CheckCircle2,
    RotateCcw,
    Sparkles,
    Info,
    AlertTriangle,
  } from '@lucide/svelte';

  import {
    SVG_W,
    SVG_H,
    BOAT_LENGTH,
    MAX_THROTTLE,
    MAX_RUDDER,
    THROTTLE_STEP,
    RUDDER_STEP,
    MAX_SPEED,
    DRAG_COEFF,
    RUDDER_EFFECT,
    WIND_DRIFT_COEFF,
    PROP_WALK_COEFF,
    MAX_BUMPS,
    BUMP_COOLDOWN,
    type WakeLine,
    type WindArrow,
  } from './docking-sim/types';
  import { SCENARIOS } from './docking-sim/scenarios';
  import { degToRad, checkCollision, checkDocked } from './docking-sim/physics';
  import HarborScene from './docking-sim/HarborScene.svelte';
  import ControlsPanel from './docking-sim/ControlsPanel.svelte';
  import InstrumentsPanel from './docking-sim/InstrumentsPanel.svelte';
  import ScenarioChecklist from './docking-sim/ScenarioChecklist.svelte';

  interface Props {
    onComplete?: (score: number) => void;
  }

  let { onComplete }: Props = $props();

  // State

  let scenarioIdx = $state(0);
  let scenarioComplete = $state<boolean[]>([false, false, false]);
  let allComplete = $state(false);

  let boatX = $state(SCENARIOS[0].boat.x);
  let boatY = $state(SCENARIOS[0].boat.y);
  let boatHeading = $state(SCENARIOS[0].boat.heading); // degrees, 0=north cw
  let boatSpeed = $state(0); // knots
  let throttle = $state(0); // -1 to 1
  let rudder = $state(0); // -30 to 30 (negative=port, positive=starboard)
  let velocityX = $state(0);
  let velocityY = $state(0);

  let bumps = $state(0);
  let lastBumpTime = $state(0);
  let statusMessage = $state('Approach the dock');
  let statusColor = $state('#22c55e');
  let scenarioFailed = $state(false);
  let scenarioDocked = $state(false);
  let running = $state(true);

  let animFrameId: number | undefined;
  let lastTime = 0;
  let svgEl: SVGSVGElement | undefined = $state();

  const scenario = $derived(SCENARIOS[scenarioIdx]);

  // Scenario management

  function loadScenario(idx: number) {
    const s = SCENARIOS[idx];
    scenarioIdx = idx;
    boatX = s.boat.x;
    boatY = s.boat.y;
    boatHeading = s.boat.heading;
    boatSpeed = 0;
    velocityX = 0;
    velocityY = 0;
    throttle = 0;
    rudder = 0;
    bumps = 0;
    scenarioFailed = false;
    scenarioDocked = false;
    statusMessage = 'Approach the dock';
    statusColor = '#22c55e';
    running = true;
    lastTime = 0;
  }

  function resetScenario() {
    loadScenario(scenarioIdx);
  }

  function resetAll() {
    scenarioComplete = [false, false, false];
    allComplete = false;
    loadScenario(0);
  }

  function advanceScenario() {
    const next = scenarioComplete.findIndex((c) => !c);
    if (next >= 0) {
      loadScenario(next);
    }
  }

  // Controls

  function throttleUp() {
    throttle = Math.min(MAX_THROTTLE, +(throttle + THROTTLE_STEP).toFixed(1));
  }
  function throttleDown() {
    throttle = Math.max(-MAX_THROTTLE, +(throttle - THROTTLE_STEP).toFixed(1));
  }
  function rudderPort() {
    rudder = Math.max(-MAX_RUDDER, rudder - RUDDER_STEP);
  }
  function rudderStarboard() {
    rudder = Math.min(MAX_RUDDER, rudder + RUDDER_STEP);
  }
  function centerRudder() {
    rudder = 0;
  }

  function handleKeydown(e: KeyboardEvent) {
    if (!running) return;
    switch (e.key) {
      case 'w': case 'W': case 'ArrowUp': e.preventDefault(); throttleUp(); break;
      case 's': case 'S': case 'ArrowDown': e.preventDefault(); throttleDown(); break;
      case 'a': case 'A': case 'ArrowLeft': e.preventDefault(); rudderPort(); break;
      case 'd': case 'D': case 'ArrowRight': e.preventDefault(); rudderStarboard(); break;
      case ' ': e.preventDefault(); centerRudder(); break;
    }
  }

  // Physics loop

  function gameLoop(timestamp: number) {
    if (!running) {
      animFrameId = requestAnimationFrame(gameLoop);
      return;
    }

    if (lastTime === 0) {
      lastTime = timestamp;
      animFrameId = requestAnimationFrame(gameLoop);
      return;
    }

    const dtMs = Math.min(timestamp - lastTime, 50); // cap at 50ms
    const dt = dtMs / 1000;
    lastTime = timestamp;

    const hRad = degToRad(boatHeading);

    // Thrust: throttle produces acceleration along heading
    const thrustAccel = throttle * 2.0; // knots/s^2

    // Speed update with drag
    boatSpeed += thrustAccel * dt;
    boatSpeed *= (1 - DRAG_COEFF * Math.abs(boatSpeed) * 10 * dt);

    // Clamp speed
    if (Math.abs(boatSpeed) < 0.01 && Math.abs(throttle) < 0.05) boatSpeed = 0;
    boatSpeed = Math.max(-MAX_SPEED * 0.6, Math.min(MAX_SPEED, boatSpeed));

    // Rudder effect: turn rate proportional to speed and rudder angle
    // At low speed, rudder has minimal effect (no steerage way)
    const speedFactor = Math.min(1, Math.abs(boatSpeed) / 1.0);
    const turnRate = rudder * RUDDER_EFFECT * speedFactor * (boatSpeed >= 0 ? 1 : -1);
    boatHeading = (boatHeading + turnRate * dt * 60 + 360) % 360;

    // Prop walk in reverse: stern kicks to port (heading turns to starboard)
    if (throttle < 0 && boatSpeed < 0) {
      boatHeading = (boatHeading + PROP_WALK_COEFF * Math.abs(throttle) * dt * 60 + 360) % 360;
    }

    // Velocity from boat heading and speed (pixels per second)
    const pxPerKnot = 30; // scaling factor
    const fwdVx = Math.sin(hRad) * boatSpeed * pxPerKnot;
    const fwdVy = -Math.cos(hRad) * boatSpeed * pxPerKnot;

    // Wind drift: lateral push proportional to exposed beam area
    // wind.angle is direction wind comes FROM; drift is in the opposite direction (where wind blows TO)
    const windRad = degToRad(scenario.wind.angle);
    const windVx = -Math.sin(windRad) * scenario.wind.speed;
    const windVy = Math.cos(windRad) * scenario.wind.speed;
    // Beam exposure: how much of the beam faces the wind
    const relWind = degToRad(scenario.wind.angle - boatHeading);
    const beamExposure = Math.abs(Math.sin(relWind));

    const driftVx = windVx * beamExposure * WIND_DRIFT_COEFF * dt * 60 * pxPerKnot;
    const driftVy = windVy * beamExposure * WIND_DRIFT_COEFF * dt * 60 * pxPerKnot;

    // Apply momentum smoothing
    velocityX = velocityX * 0.92 + (fwdVx + driftVx) * 0.08;
    velocityY = velocityY * 0.92 + (fwdVy + driftVy) * 0.08;

    const newX = boatX + velocityX * dt;
    const newY = boatY + velocityY * dt;

    // Collision check
    const now = performance.now();
    if (checkCollision(newX, newY, boatHeading, scenario)) {
      if (now - lastBumpTime > BUMP_COOLDOWN) {
        bumps++;
        lastBumpTime = now;
        statusMessage = `Bump! (${bumps}/${MAX_BUMPS})`;
        statusColor = '#ef4444';

        if (bumps >= MAX_BUMPS) {
          scenarioFailed = true;
          running = false;
          statusMessage = 'Too many bumps -- retry!';
          statusColor = '#ef4444';
        }
      }
      // Bounce: reverse velocity partially
      velocityX *= -0.3;
      velocityY *= -0.3;
      boatSpeed *= -0.3;
    } else {
      boatX = newX;
      boatY = newY;

      // Update status
      if (!scenarioFailed) {
        const spd = Math.abs(boatSpeed);
        if (spd < 0.3) {
          statusMessage = 'Very slow -- good control';
          statusColor = '#22c55e';
        } else if (spd < 1.5) {
          statusMessage = 'Approaching';
          statusColor = '#22c55e';
        } else if (spd < 2.5) {
          statusMessage = 'Moderate speed';
          statusColor = '#eab308';
        } else {
          statusMessage = 'Too fast -- slow down!';
          statusColor = '#ef4444';
        }
      }
    }

    if (!scenarioFailed && !scenarioDocked && checkDocked(boatX, boatY, boatHeading, boatSpeed, scenario)) {
      scenarioDocked = true;
      running = false;
      statusMessage = 'Docked successfully!';
      statusColor = '#22c55e';

      const newComplete = [...scenarioComplete];
      newComplete[scenarioIdx] = true;
      scenarioComplete = newComplete;

      if (newComplete.every(Boolean) && !allComplete) {
        allComplete = true;
        onComplete?.(100);
      }
    }

    animFrameId = requestAnimationFrame(gameLoop);
  }

  // Derived display values

  const speedDisplay = $derived(Math.abs(boatSpeed).toFixed(1));
  const headingDisplay = $derived(Math.round(((boatHeading % 360) + 360) % 360).toString().padStart(3, '0'));
  const throttlePercent = $derived(Math.round(throttle * 100));
  const rudderDisplay = $derived(
    rudder === 0 ? 'Midships' : rudder < 0 ? `${Math.abs(rudder)}° Port` : `${rudder}° Stbd`
  );
  const windDirLabel = $derived.by(() => {
    const dirs = ['N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'];
    return dirs[Math.round(scenario.wind.angle / 45) % 8];
  });
  const completedCount = $derived(scenarioComplete.filter(Boolean).length);

  // Wake particles

  const wakeLines = $derived.by<WakeLine[]>(() => {
    if (Math.abs(boatSpeed) < 0.15) return [];
    const hRad = degToRad(boatHeading);
    const cosH = Math.cos(hRad);
    const sinH = Math.sin(hRad);
    const sternX = boatX - sinH * 0 + sinH * (BOAT_LENGTH / 2);
    const sternY = boatY + cosH * 0 - cosH * (BOAT_LENGTH / 2);
    const count = Math.min(5, Math.floor(Math.abs(boatSpeed) * 2.5));
    const lines: WakeLine[] = [];
    const dir = boatSpeed >= 0 ? 1 : -1;
    for (let i = 1; i <= count; i++) {
      const dist = i * 8 * dir;
      const spread = i * 4;
      const bx = sternX + sinH * dist;
      const by = sternY - cosH * dist;
      lines.push({
        x1: bx - cosH * spread,
        y1: by - sinH * spread,
        x2: bx + cosH * spread,
        y2: by + sinH * spread,
        opacity: 0.4 - i * 0.07,
      });
    }
    return lines;
  });

  // Wind arrows for display

  const windArrows = $derived.by<WindArrow[]>(() => {
    const arr: WindArrow[] = [];
    const wAngle = scenario.wind.angle;
    for (let i = 0; i < 4; i++) {
      arr.push({
        x: 520 + i * 40,
        y: 20 + (i % 2) * 15,
        angle: wAngle,
      });
    }
    return arr;
  });

  // Lifecycle

  onMount(() => {
    window.addEventListener('keydown', handleKeydown);
    animFrameId = requestAnimationFrame(gameLoop);
    return () => {
      window.removeEventListener('keydown', handleKeydown);
      if (animFrameId !== undefined) cancelAnimationFrame(animFrameId);
    };
  });

  onDestroy(() => {
    if (animFrameId !== undefined) cancelAnimationFrame(animFrameId);
  });
</script>

<div class="space-y-4">
  <!-- Header -->
  <div class="flex items-start justify-between gap-4 flex-wrap">
    <div>
      <h2 class="text-2xl font-bold text-neutral-900 dark:text-white maritime-font flex items-center gap-2">
        <Anchor class="w-6 h-6 text-ocean-500" />
        Docking Simulator
      </h2>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        Scenario {scenarioIdx + 1}/3: <strong>{scenario.name}</strong> &mdash; {scenario.description}
      </p>
    </div>
    <div class="flex items-center gap-2">
      <span class="text-sm font-medium text-neutral-600 dark:text-neutral-400">
        {completedCount} / 3 docked
      </span>
      <button
        type="button"
        onclick={resetAll}
        class="inline-flex items-center gap-1 px-3 py-1.5 text-xs rounded-lg bg-neutral-100 dark:bg-neutral-800 text-neutral-600 dark:text-neutral-400 hover:bg-neutral-200 dark:hover:bg-neutral-700 transition-colors"
      >
        <RotateCcw class="w-3 h-3" />
        Reset All
      </button>
    </div>
  </div>

  <!-- SVG Harbor View -->
  <div class="relative">
    <HarborScene
      {scenario}
      {boatX}
      {boatY}
      {boatHeading}
      {rudder}
      {bumps}
      {lastBumpTime}
      {wakeLines}
      {windArrows}
      {windDirLabel}
      bind:svgEl
    />

    <!-- Overlay messages -->
    {#if scenarioDocked}
      <div
        class="absolute inset-0 flex items-center justify-center bg-black/40 rounded-xl"
        transition:fade={{ duration: 200 }}
      >
        <div class="bg-neutral-900/95 border border-green-500/50 rounded-xl p-6 text-center max-w-xs" in:fly={{ y: 10, duration: 300 }}>
          <CheckCircle2 class="w-10 h-10 mx-auto text-green-400 mb-2" />
          <h3 class="text-lg font-bold text-white maritime-font">Docked!</h3>
          <p class="text-sm text-neutral-400 mt-1">{scenario.name} complete. Bumps: {bumps}/{MAX_BUMPS}</p>
          {#if !allComplete}
            <button
              type="button"
              onclick={advanceScenario}
              class="mt-3 px-4 py-2 rounded-lg bg-ocean-600 hover:bg-ocean-500 text-white text-sm font-medium transition-colors"
            >
              Next Scenario
            </button>
          {/if}
        </div>
      </div>
    {/if}

    {#if scenarioFailed}
      <div
        class="absolute inset-0 flex items-center justify-center bg-black/40 rounded-xl"
        transition:fade={{ duration: 200 }}
      >
        <div class="bg-neutral-900/95 border border-red-500/50 rounded-xl p-6 text-center max-w-xs" in:fly={{ y: 10, duration: 300 }}>
          <AlertTriangle class="w-10 h-10 mx-auto text-red-400 mb-2" />
          <h3 class="text-lg font-bold text-white maritime-font">Too Many Bumps</h3>
          <p class="text-sm text-neutral-400 mt-1">You hit the dock {MAX_BUMPS} times. Try again with a gentler approach.</p>
          <button
            type="button"
            onclick={resetScenario}
            class="mt-3 px-4 py-2 rounded-lg bg-red-600 hover:bg-red-500 text-white text-sm font-medium transition-colors"
          >
            Retry Scenario
          </button>
        </div>
      </div>
    {/if}
  </div>

  <!-- Controls and Info panels -->
  <div class="flex flex-col md:flex-row gap-4">
    <ControlsPanel
      {throttle}
      {rudder}
      {throttlePercent}
      {running}
      onThrottleUp={throttleUp}
      onThrottleDown={throttleDown}
      onRudderPort={rudderPort}
      onRudderStarboard={rudderStarboard}
      onCenterRudder={centerRudder}
    />

    <InstrumentsPanel
      {scenario}
      {speedDisplay}
      {headingDisplay}
      {rudderDisplay}
      {windDirLabel}
      {statusMessage}
      {statusColor}
      {bumps}
      {scenarioDocked}
      {scenarioFailed}
      onResetScenario={resetScenario}
    />
  </div>

  <ScenarioChecklist
    scenarios={SCENARIOS}
    {scenarioComplete}
    {scenarioIdx}
    {allComplete}
    onLoadScenario={loadScenario}
  />

  <!-- Completion banner -->
  {#if allComplete}
    <div
      class="rounded-2xl bg-gradient-to-br from-sunset-100 to-coral-100 dark:from-sunset-950/40 dark:to-coral-950/40 border border-sunset-300 dark:border-sunset-800 p-5 text-center"
      in:fly={{ y: 8, duration: 400 }}
    >
      <Sparkles class="w-8 h-8 mx-auto text-sunset-600 dark:text-sunset-400 mb-2" />
      <h3 class="text-lg font-bold text-neutral-900 dark:text-white maritime-font">
        Lab Complete!
      </h3>
      <p class="text-sm text-neutral-600 dark:text-neutral-400 mt-1">
        You've mastered all three docking maneuvers. +100 XP
      </p>
    </div>
  {/if}

  <!-- Hint for newcomers -->
  {#if !allComplete && completedCount === 0 && !scenarioFailed && !scenarioDocked}
    <div class="text-xs text-neutral-500 dark:text-neutral-400 italic flex items-start gap-2">
      <Info class="w-3.5 h-3.5 flex-shrink-0 mt-0.5" />
      <span>
        Use W/S keys (or the throttle buttons) to control speed and A/D (or rudder buttons) to steer.
        Bring the boat into the green target zone at low speed. In reverse, prop walk will kick your stern to port -- compensate with rudder.
      </span>
    </div>
  {/if}
</div>
