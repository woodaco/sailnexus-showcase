import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, extname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, it, expect } from 'vitest';

const here = dirname(fileURLToPath(import.meta.url));
const routesRoot = join(here, '..', '..', '..', 'routes', 'app');

/**
 * Recursively collect .svelte and .ts files under a directory.
 */
function collectFiles(dir: string): string[] {
  let files: string[] = [];
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) {
      if (entry.name === '__tests__') continue;
      files = files.concat(collectFiles(full));
    } else if (entry.isFile() && ['.svelte', '.ts'].includes(extname(entry.name))) {
      files.push(full);
    }
  }
  return files;
}

/**
 * Match formatPrice( calls with a single non-comma, non-paren argument.
 * Catches formatPrice(x) but false-negatives on formatPrice(foo(bar)).
 */
const SINGLE_ARG_RE = /formatPrice\(([^,()]+)\)/g;
const LOCAL_DEF_RE = /function\s+formatPrice\b/;

describe('formatPrice currency-argument guard', () => {
  it('every formatPrice( call in boats/ and deals/ must have a second currency argument', () => {
    const dirs = ['boats', 'deals'];
    const violations: string[] = [];

    for (const sub of dirs) {
      const dirPath = join(routesRoot, sub);
      if (!existsSync(dirPath)) continue;
      const files = collectFiles(dirPath);

      for (const filePath of files) {
        const rel = filePath.replace(routesRoot + '/', '');
        const content = readFileSync(filePath, 'utf-8');
        const lines = content.split('\n');

        // If the file defines its own local formatPrice wrapper, single-arg
        // calls are safe (the wrapper passes currency to formatPriceCompact).
        const hasLocalWrapper = LOCAL_DEF_RE.test(content);
        if (hasLocalWrapper) continue;

        for (let lineIdx = 0; lineIdx < lines.length; lineIdx++) {
          const line = lines[lineIdx];
          const lineNum = lineIdx + 1;
          let match: RegExpExecArray | null;
          SINGLE_ARG_RE.lastIndex = 0;
          while ((match = SINGLE_ARG_RE.exec(line)) !== null) {
            violations.push(`${rel}:${lineNum} — formatPrice(${match[1]})`);
          }
        }
      }
    }

    expect(violations, `formatPrice() calls missing currency arg:\n${violations.join('\n')}`).toEqual([]);
  });
});
