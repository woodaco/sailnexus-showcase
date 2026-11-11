/**
 * generate-enum-types.js
 *
 * Reads all C# enum files from ../Models/Enums/ and generates
 * a TypeScript file with union types, value arrays, and label records.
 *
 * Usage: node scripts/generate-enum-types.js
 *    or: npm run generate:enums  (from frontend/)
 */

import { readFileSync, readdirSync, writeFileSync, mkdirSync } from 'fs';
import { join, dirname } from 'path';
import { fileURLToPath } from 'url';

const __filename = fileURLToPath(import.meta.url);
const __dirname = dirname(__filename);

const enumsDir = join(__dirname, '..', 'Models', 'Enums');
const outputPath = join(__dirname, '..', 'frontend', 'src', 'lib', 'types', 'enums.generated.ts');

// Read all .cs files from the enums directory
const csFiles = readdirSync(enumsDir).filter(f => f.endsWith('.cs'));

/**
 * Parse a single C# file and extract the enum name and its member names.
 * Returns null if the file contains a static class instead of an enum.
 */
function parseEnumFile(filePath) {
    const content = readFileSync(filePath, 'utf-8');

    // Skip static class definitions (ScraperDomains, ScraperErrorCodes, ServiceNames, StripeEventTypes)
    if (/public\s+static\s+class\s+/.test(content)) {
        return null;
    }

    // Match the enum declaration: public enum EnumName { ... }
    const enumMatch = content.match(/public\s+enum\s+(\w+)\s*\{([^}]+)\}/s);
    if (!enumMatch) {
        return null;
    }

    const enumName = enumMatch[1];
    const body = enumMatch[2];

    // Extract member names from the enum body.
    // Each member looks like:  MemberName = 0,
    // We need to ignore XML doc comments (/// ...) and blank lines.
    const members = [];
    const memberRegex = /^\s*(\w+)\s*=\s*\d+/gm;
    let match;
    while ((match = memberRegex.exec(body)) !== null) {
        members.push(match[1]);
    }

    if (members.length === 0) {
        return null;
    }

    return { name: enumName, members };
}

// Parse all enum files
const enums = [];
for (const file of csFiles) {
    const result = parseEnumFile(join(enumsDir, file));
    if (result) {
        enums.push(result);
    }
}

// Sort enums alphabetically by name for consistent output
enums.sort((a, b) => a.name.localeCompare(b.name));

// Generate TypeScript output
const lines = [];
lines.push('// Auto-generated from C# enums. DO NOT EDIT MANUALLY.');
lines.push('// Run: npm run generate:enums');
lines.push('');

for (const { name, members } of enums) {
    // Union type: export type ExportFormat = 'Csv' | 'Excel' | 'Pdf' | 'Json';
    const unionMembers = members.map(m => `'${m}'`).join(' | ');
    lines.push(`export type ${name} = ${unionMembers};`);

    // Values array: export const ExportFormatValues = ['Csv', 'Excel', 'Pdf', 'Json'] as const;
    const valuesArray = members.map(m => `'${m}'`).join(', ');
    lines.push(`export const ${name}Values = [${valuesArray}] as const;`);

    // Labels record: export const ExportFormatLabels: Record<ExportFormat, string> = { ... };
    const labelEntries = members.map(m => `${m}: '${m}'`).join(', ');
    lines.push(`export const ${name}Labels: Record<${name}, string> = { ${labelEntries} };`);

    lines.push('');
}

// Ensure the output directory exists
mkdirSync(dirname(outputPath), { recursive: true });

// Write the generated file
writeFileSync(outputPath, lines.join('\n'), 'utf-8');

console.log(`Generated ${enums.length} enum types -> ${outputPath}`);
