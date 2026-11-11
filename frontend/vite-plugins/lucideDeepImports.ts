import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { createRequire } from 'node:module';
import { dirname, join } from 'node:path';
import type { Plugin } from 'vite';

/**
 * Rewrites `import { Mail, LifeBuoy } from '@lucide/svelte'` into per-icon
 * deep imports (`@lucide/svelte/icons/mail`, …) at transform time.
 *
 * WHY: the `@lucide/svelte` barrel re-exports ~1,600 icon Svelte components
 * (plus `Lucide*` / `*Icon` alias names — 5,469 exports). Under vitest, the
 * first test file that touches the barrel makes Vite compile every one of
 * those components on demand: ~17 s on an idle workstation, and on the
 * shared self-hosted CI runner (which also runs the .NET build and the
 * Docker E2E stack) it crossed the 30 s test ceiling —
 * `Help Page > rendering > renders the help page heading` timed out on
 * `import('.../help/+page.svelte')`, whose only heavy import was three
 * icons from the barrel. Whichever page test hits the barrel first pays
 * the bill, so the failure moved between suites and looked flaky.
 *
 * The production build is unaffected (Rollup tree-shakes the barrel), so
 * this is wired into vitest.config.ts only. Rewriting the import instead
 * of mocking the icons keeps the tests rendering the real SVGs.
 *
 * Mapping comes from lucide's own barrel sources (dist/icons/index.js and
 * dist/aliases/*.js), so aliases such as `Edit`, `LucideMail` and
 * `MailIcon` resolve to the right icon file. Names the barrel does not map
 * to an icon file (`Icon`, `defaultAttributes`, `icons`) stay on the
 * barrel import; `type` specifiers stay as an erased `import type`.
 */
export function lucideDeepImports(): Plugin {
  const iconByExport = loadIconMap();

  const importRe = /import\s*(type\s+)?\{([^}]*)\}\s*from\s*(['"])@lucide\/svelte\3\s*;?/g;

  return {
    name: 'sailnexus:lucide-deep-imports',
    enforce: 'pre',
    transform(code, id) {
      if (!iconByExport || !/\.(svelte|ts|js)(\?|$)/.test(id) || id.includes('node_modules')) return null;
      if (!code.includes('@lucide/svelte')) return null;

      let changed = false;
      const out = code.replace(importRe, (whole, typeOnly: string | undefined, specifierList: string, quote: string) => {
        if (typeOnly) return whole;

        const deep: string[] = [];
        const keepValue: string[] = [];
        const keepType: string[] = [];
        for (const raw of specifierList.split(',')) {
          const spec = raw.trim();
          if (!spec) continue;
          const isType = /^type\s+/.test(spec);
          const bare = spec.replace(/^type\s+/, '');
          const [imported, local = imported] = bare.split(/\s+as\s+/).map((s) => s.trim());
          if (isType) {
            keepType.push(bare);
            continue;
          }
          const slug = iconByExport.get(imported);
          if (slug) {
            deep.push(`import ${local} from ${quote}@lucide/svelte/icons/${slug}${quote};`);
          } else {
            keepValue.push(bare);
          }
        }
        if (deep.length === 0) return whole;

        changed = true;
        const parts = [...deep];
        if (keepValue.length) parts.push(`import { ${keepValue.join(', ')} } from ${quote}@lucide/svelte${quote};`);
        if (keepType.length) parts.push(`import type { ${keepType.join(', ')} } from ${quote}@lucide/svelte${quote};`);
        return parts.join(' ');
      });

      return changed ? { code: out, map: null } : null;
    }
  };
}

/** `export { default as Name } from '../icons/slug.js'` → Name → slug. */
function loadIconMap(): Map<string, string> | null {
  let dist: string;
  try {
    const require = createRequire(import.meta.url);
    dist = dirname(require.resolve('@lucide/svelte/package.json'));
  } catch {
    try {
      dist = join(process.cwd(), 'node_modules', '@lucide', 'svelte');
    } catch {
      return null;
    }
  }
  dist = join(dist, 'dist');
  if (!existsSync(dist)) return null;

  const sources = [join(dist, 'icons', 'index.js')];
  const aliasDir = join(dist, 'aliases');
  if (existsSync(aliasDir)) {
    for (const f of readdirSync(aliasDir)) if (f.endsWith('.js')) sources.push(join(aliasDir, f));
  }

  // One export statement can carry several names, across lines:
  //   export { default as BarChart3,
  //   default as BarChart3Icon } from '../icons/bar-chart-3.js';
  const map = new Map<string, string>();
  const exportRe = /export\s*\{([^}]*)\}\s*from\s*['"](?:\.\.?\/)+(?:icons\/)?([\w-]+)\.(?:js|svelte)['"]/g;
  const nameRe = /default\s+as\s+(\w+)/g;
  for (const src of sources) {
    if (!existsSync(src)) continue;
    // Strip comments first: the deprecated aliases carry a JSDoc block
    // INSIDE the export braces ("{@link Funnel}"), whose closing brace
    // would end the specifier list early and drop e.g. Filter / BarChart3.
    const text = readFileSync(src, 'utf8').replace(/\/\*[\s\S]*?\*\//g, '').replace(/^\s*\/\/.*$/gm, '');
    for (const m of text.matchAll(exportRe)) {
      for (const n of m[1].matchAll(nameRe)) {
        if (!map.has(n[1])) map.set(n[1], m[2]);
      }
    }
  }
  return map.size > 0 ? map : null;
}
