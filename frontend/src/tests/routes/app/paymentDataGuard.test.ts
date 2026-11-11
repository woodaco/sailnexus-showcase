import { existsSync, readdirSync, readFileSync } from 'node:fs';
import { dirname, join, extname } from 'node:path';
import { fileURLToPath } from 'node:url';
import { describe, it, expect } from 'vitest';

const here = dirname(fileURLToPath(import.meta.url));
const srcRoot = join(here, '..', '..', '..'); // frontend/src

/**
 * S14 — raw card data must not be shipped to the backend un-validated.
 *
 * Regression guard for the pre-S09 pattern where UpdatePaymentDialog posted
 * `cardNumber`/`cvv` straight to `apiService.updatePaymentMethod()` without a
 * client-side validation pass. S09 (8091dccb) already fixed the live bug by
 * moving card management to the Stripe Customer Portal (card details now
 * "never pass through SailNexus"), so this guard runs green today; its job is
 * to fail loudly if the inline-card-data pattern ever regresses.
 *
 * Heuristic (documented trade-offs, mirroring formatPriceCurrencyGuard):
 *   For each source file under frontend/src, scan a ±WINDOW-char window around
 *   every card-data identifier. If a window contains BOTH a card identifier and
 *   an `apiService.<method>(` data call, but NO validator call, it is flagged.
 *   - False positive: a card identifier living in a comment adjacent to an
 *     apiService call. Rare; review the failure message when it trips.
 *   - False negative: card data assigned to a variable far from the apiService
 *     call (> WINDOW chars). Keep the submission inline to stay covered.
 *
 * Test files (*.test.ts / *.spec.ts / __tests__) are skipped: fixtures
 * legitimately contain card strings.
 */

const CARD_RE = /\b(cardNumber|card_number|cvv|cvc)\b/i;
const API_RE = /\bapiService\.(get|post|put|patch|delete|request|getPaged)\b/;
const VALIDATOR_RE = /\b(validatePaymentForm|validateCardNumber|validateExpiry|validateCvv)\b/;

/** How far on either side of a card identifier to look for the apiService call. */
const WINDOW = 400;

function collectFiles(dir: string): string[] {
  let files: string[] = [];
  for (const entry of readdirSync(dir, { withFileTypes: true })) {
    const full = join(dir, entry.name);
    if (entry.isDirectory()) {
      if (entry.name === '__tests__' || entry.name === 'node_modules') continue;
      files = files.concat(collectFiles(full));
    } else if (entry.isFile() && ['.svelte', '.ts'].includes(extname(entry.name))) {
      const base = entry.name;
      if (/\.(test|spec)\.ts$/.test(base)) continue;
      files.push(full);
    }
  }
  return files;
}

describe('S14 — card data posted to apiService without validation', () => {
  it('no payment source file ships cardNumber/cvv to apiService without a validator', () => {
    if (!existsSync(srcRoot)) {
      throw new Error(`src root not found: ${srcRoot}`);
    }
    const files = collectFiles(srcRoot);
    const violations: string[] = [];

    for (const filePath of files) {
      const rel = filePath.replace(srcRoot + '/', '');
      const content = readFileSync(filePath, 'utf-8');

      let match: RegExpExecArray | null;
      CARD_RE.lastIndex = 0;
      while ((match = CARD_RE.exec(content)) !== null) {
        const start = match.index;
        const windowText = content.slice(Math.max(0, start - WINDOW), start + WINDOW + 1);
        if (API_RE.test(windowText) && !VALIDATOR_RE.test(windowText)) {
          const lineNum = content.slice(0, start).split('\n').length;
          violations.push(`${rel}:${lineNum} — ${match[0]} near apiService call with no validator`);
        }
        // Avoid a zero-length infinite loop on overlapping matches.
        if (match.index === CARD_RE.lastIndex) CARD_RE.lastIndex++;
      }
    }

    expect(
      violations,
      `Card data (cardNumber/cvv/cvc) passed to apiService without a validator call:\n${violations.join('\n')}`,
    ).toEqual([]);
  });
});
