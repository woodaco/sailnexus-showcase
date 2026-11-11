#!/usr/bin/env bash
# Single source of truth for E2E shard env derivation.
#
# Sourced by both scripts/e2e-stack.sh (which uses the values to brand
# the compose call) and scripts/e2e-shard.sh (which uses them to point
# `dotnet test` at the right shard's backend). Keeping the formulas in
# one place prevents the two scripts from drifting and pointing at
# different ports.
#
# Usage:
#
#   source "$(dirname "$0")/_e2e-shard-env.sh"
#   e2e_shard_export 2          # exports SHARD_ID=2 + all *_HOST_PORT vars
#
# Idempotent — re-sourcing overrides earlier values.

# Derive every *_HOST_PORT for the given shard and export. Pre-set
# values (from CI, or an outer orchestrator) win via the `${VAR:-default}`
# fallback pattern, so callers can override individual ports without
# rebuilding the formulas.
#
# Offsets are 100 per shard for the high-numbered services, 1 per shard
# for Redis (which is single-port and densely packed in the 638x range).
# Shard 1 lands on the historical literals so single-stack behaviour is
# unchanged from pre-Phase-2.
e2e_shard_export() {
    local id="${1:-1}"
    export SHARD_ID="$id"
    export BACKEND_HOST_PORT="${BACKEND_HOST_PORT:-$((7008 + 100 * id))}"
    export PYTHON_HOST_PORT="${PYTHON_HOST_PORT:-$((7903 + 100 * id))}"
    export SQLSERVER_HOST_PORT="${SQLSERVER_HOST_PORT:-$((1336 + 100 * id))}"
    export REDIS_HOST_PORT="${REDIS_HOST_PORT:-$((6380 + id))}"
    export QDRANT_HTTP_HOST_PORT="${QDRANT_HTTP_HOST_PORT:-$((6237 + 100 * id))}"
    export QDRANT_GRPC_HOST_PORT="${QDRANT_GRPC_HOST_PORT:-$((6238 + 100 * id))}"
    export FLARESOLVERR_HTTP_HOST_PORT="${FLARESOLVERR_HTTP_HOST_PORT:-$((8095 + 100 * id))}"
    export FLARESOLVERR_METRICS_HOST_PORT="${FLARESOLVERR_METRICS_HOST_PORT:-$((8096 + 100 * id))}"
}

# Compute the per-shard backend port for a given shard id WITHOUT
# exporting anything — useful when the orchestrator just needs to know
# where to point `dotnet test` for a shard whose env is already set.
e2e_shard_backend_port() { echo $((7008 + 100 * ${1:-1})); }
e2e_shard_python_port()  { echo $((7903 + 100 * ${1:-1})); }
e2e_shard_sql_port()     { echo $((1336 + 100 * ${1:-1})); }
