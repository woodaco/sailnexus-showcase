#!/usr/bin/env bash
# Manual-run helper: regenerates frontend/src/lib/types/generated/ from the
# backend OpenAPI spec. Requires the backend to be running and reachable at
# $OPENAPI_URL (defaults to http://127.0.0.1:7107/swagger/v1/swagger.json).
#
# NOTE: intentionally NOT wired into `prebuild` — offline builds must still
# work. Run `npm run generate-types` from frontend/ whenever backend DTOs
# change, then commit the generated output.
set -euo pipefail

OPENAPI_URL="${OPENAPI_URL:-http://127.0.0.1:7107/swagger/v1/swagger.json}"
OUT_DIR="$(cd "$(dirname "$0")/.." && pwd)/frontend/src/lib/types/generated"
TMP=$(mktemp)
trap 'rm -f "$TMP"' EXIT

echo "Fetching OpenAPI spec from $OPENAPI_URL..."
curl -fsSL "$OPENAPI_URL" -o "$TMP"

rm -rf "$OUT_DIR"
mkdir -p "$OUT_DIR"

npx --yes @openapitools/openapi-generator-cli generate \
  -i "$TMP" -g typescript-fetch -o "$OUT_DIR" \
  --additional-properties=supportsES6=true,withInterfaces=true,typescriptThreePlus=true,modelPropertyNaming=original

echo "Generated types written to $OUT_DIR"
