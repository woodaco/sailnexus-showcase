import { tick } from 'svelte';

/**
 * Wait for Svelte reactivity to settle.
 * Use after triggering state changes in stores or components.
 */
export async function flushReactivity(): Promise<void> {
  await tick();
  await tick();
}

/**
 * Helper for testing store state transitions.
 * Runs the action and waits for reactivity to settle.
 */
export async function actAndFlush(action: () => void | Promise<void>): Promise<void> {
  await action();
  await flushReactivity();
}
