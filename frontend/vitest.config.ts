import { defineConfig } from 'vitest/config';
import { sveltekit } from '@sveltejs/kit/vite';
import { svelteTesting } from '@testing-library/svelte/vite';
import { lucideDeepImports } from './vite-plugins/lucideDeepImports';
import { fileURLToPath } from 'node:url';
import { dirname, join } from 'node:path';
import { mkdirSync } from 'node:fs';

// Redirect Node's os.tmpdir() to a workspace-local dir for the duration of the
// test run. The Svelte/esbuild transform pipeline writes per-module SHM blobs
// to os.tmpdir(); on the clinux self-hosted runner /tmp is a 63G tmpfs that
// sits ~full under concurrent workloads, so that write dies with ENOSPC mid-run
// (kills 143/168 test files even though every individual test passes). The
// worktree's own volume (/home, 124G) is not full, so park the temp files
// beside the cacheDir below — gitignored, regenerated every run, and per-repo
// (no UID-shared /tmp/vite-cache EACCES like the old global cache had).
// Set before any plugin resolves the temp path.
const localTmp = join(dirname(fileURLToPath(import.meta.url)), 'node_modules', '.vite', 'tmp');
try { mkdirSync(localTmp, { recursive: true }); } catch { /* read-only FS: fall through to default */ }
process.env.TMPDIR = localTmp;
process.env.TEMP = localTmp;
process.env.TMP = localTmp;

export default defineConfig({
  // lucideDeepImports goes first (enforce: pre) so the barrel import is
  // rewritten before the Svelte compiler sees the file — see the plugin
  // for why the @lucide/svelte barrel is a 17-30 s cost under vitest.
  plugins: [lucideDeepImports(), sveltekit(), svelteTesting()],
  // Workspace-local cache so it isn't shared across UIDs (gh-runner vs
  // dev user) — `/tmp/vite-cache` ownership clashes between CI and local
  // runs caused EACCES on _svelte_metadata.json.
  cacheDir: './node_modules/.vite',
  test: {
    environment: 'happy-dom',
    include: ['src/**/*.{test,spec}.{ts,js}'],
    globals: true,
    setupFiles: ['./src/tests/setup.ts'],
    css: false,
    mockReset: true,
    restoreMocks: true,
    reporters: ['default', 'junit'],
    outputFile: {
      junit: './test-results/junit.xml'
    },
    // The full suite runs via the .NET FrontendVitestTests wrapper on the
    // shared self-hosted CI runner (alongside e2e + dev). Default parallelism
    // over-subscribed the loaded runner and tests spuriously hit the 10s
    // ceiling (non-deterministic timeout flakes across unrelated suites that
    // pass in isolation). Cap workers to cut contention and give generous
    // ceilings — these only affect slow-under-load tests, not happy-path
    // wall-clock.
    maxWorkers: '25%',
    minWorkers: 1,
    testTimeout: 30000,
    hookTimeout: 60000,
    coverage: {
      provider: 'v8',
      include: [
        'src/lib/stores/**',
        'src/lib/utils/**',
        'src/lib/services/**',
        'src/lib/hooks/**'
      ],
      exclude: [
        'src/lib/components/ui/**',
        'src/lib/components/globe/**',
        'src/lib/components/map/**',
        'src/lib/components/charts/**',
        '**/*.d.ts',
        '**/index.ts'
      ],
      reporter: ['text', 'html', 'lcov']
    }
  }
  // Note: Do NOT add `define: { global: 'globalThis' }` — it causes Vitest to
  // hang by replacing the literal word "global" in Vitest's own internal code,
  // leading to infinite loops and process timeouts.
});
