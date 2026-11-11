#!/usr/bin/env bash
# SailNexus E2E sharded test orchestrator.
#
# Brings up N copies of the E2E stack (`sailnexus-e2e-1`, `sailnexus-e2e-2`,
# …) on the same host, distributes scenarios across them via Reqnroll
# group tags, runs `dotnet test` against each shard in parallel, and
# aggregates results. The merged TRX files land under
# `./TestResults/E2E/shard-<id>/` so the existing `ci.yml` summary
# generator (which globs `./TestResults/E2E/**/*.trx`) picks them up
# without changes.
#
# Single-shard fallback: setting --shards 1 (or running e2e-stack.sh
# directly) is the historical path and behaves identically to today.
#
# Usage:
#   scripts/e2e-shard.sh test [--shards N] [--profile pr|main] [--manifest path]
#                             [-- extra dotnet test args]
#
#   --shards N         Override the manifest's shards_for_<profile> count.
#   --profile pr|main  Override auto-detection (default: 'pr' if GITHUB_EVENT_NAME
#                      is 'pull_request', else 'main'). Decides which
#                      shard array is read from the manifest.
#   --manifest path    Path to the shard manifest JSON (default: scripts/e2e-shards.json).
#
# Failure semantics: exits non-zero if ANY shard fails. Each shard tears
# its own stack down on completion (success or failure), so a hung
# orchestrator never leaks containers.

set -euo pipefail

cd "$(dirname "$0")/.."

# Single source of truth for per-shard port formulas (also sourced by
# scripts/e2e-stack.sh — keeps the two scripts from drifting).
source "$(dirname "$0")/_e2e-shard-env.sh"

MANIFEST="scripts/e2e-shards.json"
PROFILE=""
SHARDS=""
EXTRA_ARGS=()
FILTER_BASE="Category=e2e&Category!=flaky"

# Argument parsing. `--` separates orchestrator args from the dotnet
# test passthrough.
parsing_extra=0
while [[ $# -gt 0 ]]; do
    if [[ "$parsing_extra" == 1 ]]; then
        EXTRA_ARGS+=("$1"); shift; continue
    fi
    case "$1" in
        test)            shift ;;
        --shards)        SHARDS="$2"; shift 2 ;;
        --profile)       PROFILE="$2"; shift 2 ;;
        --manifest)      MANIFEST="$2"; shift 2 ;;
        --filter-base)   FILTER_BASE="$2"; shift 2 ;;
        --)              parsing_extra=1; shift ;;
        -h|--help)
            sed -n '2,/^$/p' "$0" | sed 's/^# \{0,1\}//'
            exit 0
            ;;
        *)
            echo "e2e-shard.sh: unknown argument: $1" >&2
            exit 2
            ;;
    esac
done

if [[ ! -f "$MANIFEST" ]]; then
    echo "e2e-shard.sh: manifest not found at $MANIFEST" >&2
    exit 2
fi

# Auto-detect profile from CI env if not explicit.
if [[ -z "$PROFILE" ]]; then
    if [[ "${GITHUB_EVENT_NAME:-}" == "pull_request" ]]; then
        PROFILE="pr"
    else
        PROFILE="main"
    fi
fi
case "$PROFILE" in
    pr|main) ;;
    *) echo "e2e-shard.sh: invalid --profile '$PROFILE' (expected pr|main)" >&2; exit 2 ;;
esac

# Default shard count from manifest.
if [[ -z "$SHARDS" ]]; then
    SHARDS=$(python3 -c "import json,sys; m=json.load(open('$MANIFEST')); print(m['shards_for_$PROFILE'])")
fi
if ! [[ "$SHARDS" =~ ^[1-9][0-9]*$ ]]; then
    echo "e2e-shard.sh: invalid --shards '$SHARDS' (expected positive integer)" >&2
    exit 2
fi

# Read filters for each shard from the manifest. Output one line per
# shard: "<id>\t<filter>".
shard_assignments=$(python3 - <<PY
import json
m = json.load(open("$MANIFEST"))
key = "shards_$PROFILE"
shards = m[key]
want = $SHARDS
if want > len(shards):
    print(f"e2e-shard.sh: manifest's '{key}' has {len(shards)} entries but --shards={want} requested", file=__import__("sys").stderr)
    raise SystemExit(2)
for s in shards[:want]:
    print(f"{s['id']}\t{s['filter']}")
PY
) || { echo "e2e-shard.sh: failed to read manifest" >&2; exit 2; }

if [[ -z "$shard_assignments" ]]; then
    echo "e2e-shard.sh: manifest produced no shard assignments" >&2
    exit 2
fi

ARTIFACTS_ROOT="${E2E_ARTIFACTS_PATH:-./TestResults/E2E}"
mkdir -p "$ARTIFACTS_ROOT"

# JWT triple — must match the docker-compose backend env exactly so
# tokens minted by each shard's test process validate against that
# shard's running backend. Same values as e2e-stack.sh's
# export_e2e_env (kept in sync intentionally).
export Jwt__Key="${Jwt__Key:-E2ETestJwtSecretKeyAtLeast32CharactersLongForHmacSha256_DoNotUseInProduction}"
export Jwt__Issuer="${Jwt__Issuer:-SailNexus}"
export Jwt__Audience="${Jwt__Audience:-SailNexusUsers}"

echo "==============================================================="
echo "e2e-shard: profile=$PROFILE shards=$SHARDS"
echo "  manifest:    $MANIFEST"
echo "  artifacts:   $ARTIFACTS_ROOT"
echo "  filter-base: $FILTER_BASE"
echo "  MANAGED_LLM_ENABLED: ${MANAGED_LLM_ENABLED:-(unset, compose defaults to false)}"
echo "==============================================================="

# The managed-LLM runtime is still single-shard only — but no longer
# because of container identity. Managed containers are now stack-scoped
# (sailnexus-llama-<stack>-<instance id>-<name>, com.sailnexus.stack
# label = sailnexus-e2e-<shard>), each shard's reconciler ignores every
# other shard's containers, and no host port is published, so shards can
# no longer force-remove each other's llama-servers or fight over a port.
# What remains shared is everything outside the container namespace:
#   * one models directory — every shard mounts ${PWD}/dev-data/models
#     (ManagedLlm__ModelsHostPath), so two shards' auto-start would
#     download / hash / rename the same GGUFs into the same files at once;
#   * one GPU — each shard's seeded qwen-text is a CUDA instance with all
#     layers offloaded, and N of them would contend for the one card
#     outside gpu-broker.
# Refuse rather than race.
case "${MANAGED_LLM_ENABLED:-false}" in
    true|True|TRUE|1)
        if [[ "$SHARDS" -gt 1 ]]; then
            echo "e2e-shard.sh: MANAGED_LLM_ENABLED=true is single-shard only (got --shards $SHARDS)." >&2
            echo "e2e-shard.sh: every shard shares one GGUF models directory and one GPU; rerun with --shards 1 or without MANAGED_LLM_ENABLED." >&2
            exit 2
        fi
        ;;
esac

# Per-shard runner. Brings up the shard, runs dotnet test against it,
# tears it down. Writes its final exit code to a file the orchestrator
# can collect via `wait`. Errors during stack-up are recorded as
# exit-code 90; test failures keep dotnet test's own exit code.
run_shard() {
    local id="$1" filter="$2"
    local shard_artifacts="${ARTIFACTS_ROOT}/shard-${id}"
    mkdir -p "$shard_artifacts"
    local log="${shard_artifacts}/orchestrator.log"
    local rc_file="${shard_artifacts}/exit-code"

    # All output for this shard goes to its log AND to stdout with a
    # prefix so a tail -f on either is intelligible.
    exec > >(while IFS= read -r line; do printf '[shard-%s] %s\n' "$id" "$line"; done | tee -a "$log") 2>&1

    echo ">> bringing up stack (SHARD_ID=$id)"
    if ! SHARD_ID="$id" ./scripts/e2e-stack.sh up; then
        echo ">> stack-up FAILED" >&2
        echo 90 > "$rc_file"
        return 0  # don't propagate — orchestrator reads the rc file
    fi

    # Per-shard env for dotnet test. Port formulas come from
    # _e2e-shard-env.sh — the same helper e2e-stack.sh uses, so the
    # two scripts can't disagree about where shard N's backend lives.
    local backend_port python_port sqlserver_port
    backend_port=$(e2e_shard_backend_port "$id")
    python_port=$(e2e_shard_python_port "$id")
    sqlserver_port=$(e2e_shard_sql_port "$id")

    # THE CSPROJ PINS Tests/E2E/e2e.runsettings, AND RUNSETTINGS ENV VARS
    # WIN OVER THE AMBIENT ENVIRONMENT. RunSettingsFilePath in
    # SailNexus.Tests.E2E.csproj makes every `dotnet test` load that file,
    # and vstest applies its <EnvironmentVariables> to the test host ON TOP
    # of whatever the parent process exported — so the per-shard exports
    # below were overridden by the file's single-stack values (:7108,
    # :8003, 1436). Shard 1 owns exactly those ports, so it looked fine;
    # every other shard was quietly pointed at shard 1's backend and DB,
    # and the two ran their scenario resets against one database. That
    # is where the "stochastic" cross-scenario pollution came from.
    #
    # So each shard gets its own runsettings: the template with the three
    # single-stack ports and the artifacts path rewritten, passed with an
    # explicit --settings, which takes precedence over the csproj default.
    # The template stays the one Test Explorer uses for the local flow.
    local settings="${shard_artifacts}/e2e.shard-${id}.runsettings"
    sed -e "s#localhost:7108#localhost:${backend_port}#g" \
        -e "s#localhost:8003#localhost:${python_port}#g" \
        -e "s#127\.0\.0\.1,1436#127.0.0.1,${sqlserver_port}#g" \
        -e "s#\./TestResults/E2E#${shard_artifacts}#g" \
        Tests/E2E/e2e.runsettings > "$settings"
    # Match the VALUES the sed rewrote, not bare port numbers: the template's
    # own comment names the shard-1 ports, and a bare-number grep tripped on it.
    if [ "$id" != 1 ] && grep -vE '^\s*(<!--|--)' "$settings" | grep -qE "localhost:7108|localhost:8003|127\.0\.0\.1,1436"; then
        echo ">> per-shard runsettings still carries a shard-1 port — template drifted" >&2
        echo 91 > "$rc_file"
        SHARD_ID="$id" ./scripts/e2e-stack.sh down || true
        return 0
    fi
    echo ">> runsettings: $settings (backend :${backend_port}, python :${python_port}, sql ,${sqlserver_port})"

    # HEADLESS FIREFOX STILL WANTS A DISPLAY ON THIS RUNNER. The self-hosted
    # runner is a systemd service with an empty environment (no DISPLAY, no
    # session). Under that, every browser scenario dies at its first
    # page.goto with a bare Playwright `<unknown error>` and the browser
    # stderr shows "RenderCompositorSWGL failed mapping default framebuffer"
    # — the software compositor cannot map its framebuffer with no X
    # connection at all. The same build passes from a desktop session, and
    # the API-only scenarios pass in both. So when there is no DISPLAY,
    # give Firefox a virtual one via xvfb-run (-a picks a free display, so
    # parallel shards do not collide). With a DISPLAY already set — the
    # local flow — this is a no-op.
    local -a launcher=()
    if [ -z "${DISPLAY:-}" ] && command -v xvfb-run >/dev/null 2>&1; then
        launcher=(xvfb-run -a --server-args="-screen 0 1920x1080x24 -nolisten tcp")
        echo ">> no DISPLAY: running dotnet test under xvfb-run"
    fi

    local rc=0
    SHARD_ID="$id" \
    ASPNETCORE_ENVIRONMENT=Testing \
    CI="${CI:-true}" \
    E2E_USE_EXTERNAL_STACK=1 \
    E2E_BASE_URL="http://localhost:${backend_port}" \
    E2E_FRONTEND_URL="http://localhost:${backend_port}" \
    E2E_BACKEND_URL="http://localhost:${backend_port}" \
    E2E_HEADLESS="${E2E_HEADLESS:-true}" \
    E2E_BROWSER="${E2E_BROWSER:-firefox}" \
    E2E_ARTIFACTS_PATH="$shard_artifacts" \
    PythonScraperService__BaseUrl="http://localhost:${python_port}" \
    PythonScraperService__ApiKey="test-api-key-for-e2e" \
    ConnectionStrings__DefaultConnection="Server=127.0.0.1,${sqlserver_port};Database=SailboatNexus;User Id=sa;Password=E2EPassword!ForCI123;TrustServerCertificate=true;MultipleActiveResultSets=true" \
    SAILNEXUS_SKIP_E2E_STACK=true \
        "${launcher[@]}" dotnet test Tests/SailNexus.Tests.E2E.csproj \
            --no-build \
            --configuration Release \
            --settings "$settings" \
            --filter "${FILTER_BASE}&(${filter})" \
            --logger "trx;LogFileName=e2e-test-results.trx" \
            --logger "console;verbosity=normal" \
            --results-directory "$shard_artifacts" \
            "${EXTRA_ARGS[@]}" \
        || rc=$?

    # Capture container logs BEFORE teardown — `compose down` removes
    # the containers and `compose logs` returns empty after that. Lands
    # alongside the TRX/screenshots/traces in the per-shard artifacts
    # directory so a failure investigation has everything in one place.
    docker compose -p "sailnexus-e2e-${id}" -f docker-compose.e2e.yml logs --no-color \
        > "${shard_artifacts}/compose.log" 2>&1 || true

    echo ">> dotnet test exit=$rc — tearing down"
    SHARD_ID="$id" ./scripts/e2e-stack.sh down || true

    echo "$rc" > "$rc_file"
}

# Spawn all shards in parallel. Each subshell's run_shard handles its
# own teardown; the orchestrator only needs to wait for them.
pids=()
while IFS=$'\t' read -r shard_id shard_filter; do
    [[ -z "$shard_id" ]] && continue
    ( run_shard "$shard_id" "$shard_filter" ) &
    pids+=($!)
done <<< "$shard_assignments"

# Wait for every shard to complete. We don't use `wait -n` early-exit
# because we want every shard to clean up its own containers; a hung
# orchestrator that killed a still-running shard would leak Docker
# state. The slowest shard sets the wall-clock floor anyway.
for pid in "${pids[@]}"; do
    wait "$pid" || true
done

# Aggregate exit codes. Any non-zero shard makes the orchestrator
# non-zero.
overall=0
echo "==============================================================="
echo "e2e-shard: collecting per-shard exit codes"
while IFS=$'\t' read -r shard_id _; do
    [[ -z "$shard_id" ]] && continue
    rc_file="${ARTIFACTS_ROOT}/shard-${shard_id}/exit-code"
    if [[ -r "$rc_file" ]]; then
        rc=$(cat "$rc_file")
        printf '  shard %s: exit=%s\n' "$shard_id" "$rc"
        if [[ "$rc" != 0 ]]; then overall=1; fi
    else
        printf '  shard %s: NO EXIT-CODE FILE — treating as failed\n' "$shard_id" >&2
        overall=1
    fi
done <<< "$shard_assignments"
echo "e2e-shard: overall exit=$overall"
echo "==============================================================="

exit "$overall"
