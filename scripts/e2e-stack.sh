#!/usr/bin/env bash
# SailNexus E2E test stack wrapper. Brings up docker-compose.e2e.yml ON
# DEMAND (project name `sailnexus-e2e-${SHARD_ID}` so it can never
# collide with the `sailnexus` dev project, the `sailnexus-test`
# integration project, or another e2e shard), runs the BDD/Playwright
# suite, and tears the stack down again.
#
# Coexists with the dev stack and the integration test stack — all
# three use distinct host ports and distinct compose project names.
# Multiple shards of this stack also coexist with each other: each
# shard gets its own `-${SHARD_ID}` project + container names and a
# +100-port offset. See docker-compose.e2e.yml for the port matrix.
#
# Usage:
#   scripts/e2e-stack.sh up                    # single shard (SHARD_ID=1)
#   SHARD_ID=2 scripts/e2e-stack.sh up         # bring up shard 2 in parallel
#   scripts/e2e-stack.sh down                  # tear stack down + wipe volumes
#   scripts/e2e-stack.sh status                # ps + resource usage
#   scripts/e2e-stack.sh logs [svc]
#   scripts/e2e-stack.sh test [-- extra dotnet test args]
#       # up → run Category=E2E (firefox, headless) → down (regardless of outcome)
#
# Multi-shard orchestration (parallel test execution across N shards)
# lives in scripts/e2e-shard.sh — that's the entry point CI calls.
# This script remains the single-shard primitive.
#
# Network:
#   The compose file attaches the backend to the external
#   `sailnexus-llm` network and mounts /var/run/docker.sock so the
#   backend can spawn managed-LLM siblings. Managed-LLM is OFF by
#   default for E2E (docker-compose.e2e.yml: MANAGED_LLM_ENABLED
#   defaults to false) and CI keeps it off for every run: no enabled
#   scenario needs a live model, and the backend's LlmServer rows point
#   at the host's llama-servers instead (see the compose file).
#
#   MANAGED_LLM_ENABLED=true is a single-shard, bring-your-own-models
#   opt-in: E2ELlmBootstrapHostedService spawns e2e-text / e2e-embed
#   from GGUFs that must already be in ./dev-data/models (checked by
#   require_managed_llm_models below). Container identity is shard-safe
#   (names and the com.sailnexus.stack label carry sailnexus-e2e-<shard>,
#   no host port is published), but every shard shares one models
#   directory and one GPU, so e2e-shard.sh still refuses it with more
#   than one shard.

set -euo pipefail

cd "$(dirname "$0")/.."

# Shard identity. Defaults to 1 so the single-stack workflow
# (developer typing `e2e-stack.sh up` by hand, VS Code F5, the
# existing CI `e2e-stack.sh up` step) is byte-identical to today:
# same project name, same host ports.
#
# Port derivation lives in scripts/_e2e-shard-env.sh as the single
# source of truth so e2e-shard.sh can't drift apart from us.
source "$(dirname "$0")/_e2e-shard-env.sh"
e2e_shard_export "${SHARD_ID:-1}"

PROJECT="sailnexus-e2e-${SHARD_ID}"
COMPOSE_FILE="docker-compose.e2e.yml"

# shellcheck source=./_stack-lock.sh
source "$(dirname "$0")/_stack-lock.sh"

# Reap managed-LLM siblings, but ONLY when no other sailnexus-e2e-*
# shard is still up. With shared LLM across shards (one set of
# e2e-text / e2e-embed containers labelled sailnexus-e2e, adopted by
# every shard's bootstrap), a blind reap would kill containers a
# sibling shard is actively using.
#
# "Other shards" means any container whose name starts with
# `backend-e2e-` and whose label `com.docker.compose.project` is one
# of the sailnexus-e2e-* projects OTHER than ours. If any exist, we
# leave the LLM alone. If none exist, we own the cleanup.
maybe_reap_managed_llama() {
    local other
    other=$(docker ps -q \
        --filter "label=com.docker.compose.project" \
        --filter "name=^backend-e2e-" 2>/dev/null \
        | while read -r id; do
            proj=$(docker inspect -f '{{ index .Config.Labels "com.docker.compose.project" }}' "$id" 2>/dev/null || true)
            if [[ "$proj" =~ ^sailnexus-e2e- ]] && [[ "$proj" != "$PROJECT" ]]; then
                echo "$id"
            fi
        done)
    if [[ -n "$other" ]]; then
        echo ">> other e2e shard still running — leaving managed-LLM siblings in place"
        return 0
    fi
    local ids
    ids=$(docker ps -aq --filter "label=com.sailnexus.managed=true" 2>/dev/null || true)
    if [[ -n "$ids" ]]; then
        local count
        count=$(echo "$ids" | wc -l)
        echo ">> reaping $count managed-LLM sibling(s)"
        docker rm -f $ids >/dev/null 2>&1 || true
    fi
}

# Atomic stack mutex — tears down sailnexus / sailnexus-test if either
# has any containers (running, stopped, or `Created`). The previous
# `docker ps | grep -x backend` form returned green when the dev backend
# was stopped but dev redis/sqlserver/qdrant were still up, allowing
# both stacks to run side by side and contend over the
# `sailnexus-llm` network. See scripts/_stack-lock.sh.
#
# Lock is per-shard (sailnexus-e2e-${SHARD_ID}) so parallel shards
# don't lock each other out, but they all collectively block the dev
# and integration-test stacks via the cross-family check inside
# acquire_stack_lock.
ensure_other_stack_down() {
    acquire_stack_lock "$PROJECT" || exit $?
}

compose() {
    docker compose -p "$PROJECT" -f "$COMPOSE_FILE" "$@"
}

# E2E test process env vars — exported so dotnet test (in the `test`
# subcommand) inherits them. The fixture's external-stack mode reads
# E2E_USE_EXTERNAL_STACK=1 and skips its in-process backend bootstrap,
# pointing Playwright at the real backend container instead.
export_e2e_env() {
    export ASPNETCORE_ENVIRONMENT=Testing
    export CI="${CI:-true}"
    export E2E_USE_EXTERNAL_STACK=1
    export E2E_BASE_URL="http://localhost:${BACKEND_HOST_PORT}"
    export E2E_FRONTEND_URL="http://localhost:${BACKEND_HOST_PORT}"
    export E2E_BACKEND_URL="http://localhost:${BACKEND_HOST_PORT}"
    export E2E_HEADLESS="${E2E_HEADLESS:-true}"
    export E2E_BROWSER="${E2E_BROWSER:-firefox}"
    export E2E_ARTIFACTS_PATH="${E2E_ARTIFACTS_PATH:-./TestResults/E2E}"
    export PythonScraperService__BaseUrl="http://localhost:${PYTHON_HOST_PORT}"
    export PythonScraperService__ApiKey="test-api-key-for-e2e"
    # SQL connection from the test process (rare — most tests hit HTTP)
    # uses the host-shifted port.
    export ConnectionStrings__DefaultConnection="Server=127.0.0.1,${SQLSERVER_HOST_PORT};Database=SailboatNexus;User Id=sa;Password=E2EPassword!ForCI123;TrustServerCertificate=true;MultipleActiveResultSets=true"
    # JWT triple — must match the docker-compose backend env exactly so
    # tokens minted by the test process validate against the running backend.
    # E2EJwtConfig.Resolve() reads these first, then falls back to appsettings.Testing.json.
    export Jwt__Key="E2ETestJwtSecretKeyAtLeast32CharactersLongForHmacSha256_DoNotUseInProduction"
    export Jwt__Issuer="SailNexus"
    export Jwt__Audience="SailNexusUsers"
    # Tests/SailNexus.Tests.E2E.csproj has a BeforeTargets=VSTest hook that
    # runs `compose up -d --build --wait` so every entry point (CLI, Test
    # Explorer, launch configs) gets a current backend container. Inside
    # this script we already call compose ourselves before invoking
    # dotnet test, so set the skip flag to avoid a redundant second
    # rebuild. The MSBuild target still fires for any other entry point.
    export SAILNEXUS_SKIP_E2E_STACK=true
}

# docker-compose.e2e.yml bind-mounts ./frontend/build over the backend
# image's baked-in wwwroot/dist so a host `npm run build` is live without an
# image rebuild. When the host directory is missing, Docker silently creates
# it empty and the mount HIDES the baked-in build: every page 404s on
# app.html (the SPA shell) and Firefox aborts each navigation with a bare
# "<unknown error>" — the whole browser suite fails with no useful message.
# Refuse to bring the stack up until the build exists.
require_frontend_build() {
    if [ ! -f frontend/build/app.html ]; then
        echo "!! frontend/build/app.html is missing — the E2E backend bind-mounts" >&2
        echo "!! ./frontend/build over its baked-in frontend, so the stack would" >&2
        echo "!! serve 404 for every page. Run:  cd frontend && npm ci && npm run build" >&2
        exit 1
    fi
}

# MANAGED_LLM_ENABLED=true needs the E2E GGUFs on the host BEFORE the stack
# comes up. Without them E2ELlmBootstrapHostedService throws — but the host
# runs with BackgroundServiceExceptionBehavior.Ignore, so the backend still
# turns healthy, and ManagedLlmAutoStartHostedService then downloads ~6.5 GB
# of seeded GGUFs and crash-loops the seeded CUDA qwen-text instance for the
# rest of the run. Refuse up front instead.
require_managed_llm_models() {
    case "${MANAGED_LLM_ENABLED:-false}" in
        true|True|TRUE|1) ;;
        *) return 0 ;;
    esac
    local dir="dev-data/models" missing=() f
    for f in Qwen3.5-9B-Q4_K_M.gguf nomic-embed-text-v1.5.Q8_0.gguf; do
        [ -s "$dir/$f" ] || missing+=("$dir/$f")
    done
    if [ "${#missing[@]}" -gt 0 ]; then
        echo "!! MANAGED_LLM_ENABLED=true but the E2E GGUFs are missing:" >&2
        printf '!!   %s\n' "${missing[@]}" >&2
        echo "!! Copy them from the dev stack's models volume, or run without" >&2
        echo "!! MANAGED_LLM_ENABLED (the default — no scenario needs it)." >&2
        exit 1
    fi
}

cmd="${1:-up}"
shift || true

case "$cmd" in
    up)
        # Before taking the stack lock, so a refused start leaves no lock.
        require_frontend_build
        require_managed_llm_models
        ensure_other_stack_down
        # Pre-emptive LLM reap only if no other shard is up. The
        # bootstrap on the backend side is idempotent (adopts an
        # existing labelled container instead of spawning a
        # duplicate), so leaving them in place across shards is the
        # whole point of the share.
        maybe_reap_managed_llama
        # Pre-create the external sailnexus-llm network the compose
        # file attaches to (it's marked `external: true` so compose
        # won't create it — fresh hosts and the orchestrator both
        # need this to be present before `compose up`). Idempotent:
        # a parallel shard racing to create it will see the second
        # `create` fail harmlessly under `|| true`.
        docker network create sailnexus-llm 2>/dev/null || true
        compose up -d --build --wait
        echo ">> shard ${SHARD_ID} healthy at http://localhost:${BACKEND_HOST_PORT}"
        echo ">> tear down with: $0 down"
        ;;
    down)
        # NEVER pass --remove-orphans here. Project isolation makes that
        # unnecessary, and adding it has historically collapsed dev
        # containers into other test projects.
        compose down -v
        # Reap AFTER compose down so the running-shard check sees the
        # accurate post-teardown state. If we're the last e2e shard,
        # this kills the LLM siblings; otherwise they stay for the
        # remaining shards.
        maybe_reap_managed_llama
        release_stack_lock "$PROJECT"
        echo ">> shard ${SHARD_ID} down, volumes wiped."
        ;;
    status)
        compose ps
        echo
        ids=$(compose ps -q 2>/dev/null || true)
        if [[ -n "$ids" ]]; then
            docker stats --no-stream --format "table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}" $ids 2>/dev/null || true
        fi
        echo
        echo "Stack locks:"
        stack_lock_describe sailnexus
        stack_lock_describe "$PROJECT"
        stack_lock_describe sailnexus-test
        ;;
    logs)
        compose logs --no-follow --no-log-prefix --tail=500 "$@"
        ;;
    test)
        require_frontend_build
        require_managed_llm_models
        ensure_other_stack_down
        # Release our lock on ANY exit from the test path (success,
        # failure, SIGINT, watchdog kill). The `compose down` at the
        # end of the happy path bypasses `e2e-stack.sh down`, so the
        # lock would otherwise leak when `test` exits.
        trap 'release_stack_lock "$PROJECT"' EXIT INT TERM
        # Do NOT pre-emptively kill managed llama-server containers.
        # If the previous `test` invocation left them running and the
        # sqlserver-e2e volume still has matching DB rows, the
        # reconciler's adoption pass on backend boot recognizes them
        # and skips the full ~60s respawn — bootstrap finishes in ~3s.
        # Containers without matching DB rows are force-removed by the
        # reconciler's orphan path, so a stale leftover never lingers.
        # Pre-create the LLM network so the e2e compose file can attach
        # backend-e2e and python-scraper-e2e to it without owning it
        # (declared `external: true` in docker-compose.e2e.yml).
        docker network create sailnexus-llm 2>/dev/null || true
        compose up -d --build --wait

        export_e2e_env
        # A caller --filter narrows the run instead of replacing it: dotnet
        # test accepts only one --filter, so passing a second one used to
        # abort before a single test ran. AND it onto Category=E2E.
        test_filter="Category=E2E"
        extra_args=()
        while [ $# -gt 0 ]; do
            case "$1" in
                --filter)
                    [ $# -ge 2 ] || { echo "--filter needs an expression" >&2; exit 2; }
                    test_filter="Category=E2E&($2)"; shift 2 ;;
                --filter=*)
                    test_filter="Category=E2E&(${1#--filter=})"; shift ;;
                *)
                    extra_args+=("$1"); shift ;;
            esac
        done
        echo ">> shard ${SHARD_ID}: running ${test_filter} (browser=${E2E_BROWSER}, headless=${E2E_HEADLESS}) against ${E2E_BASE_URL}"
        rc=0
        log_file=$(mktemp -t e2e-test-XXXXXX.log)
        # verbosity=detailed makes Reqnroll log each step's start AND
        # end with timing — without this the console only shows scenario
        # boundaries, so a hang inside a step looks identical to "slow
        # but progressing". With detailed output, the watchdog's
        # log-stale signal correlates with an actual hung step.
        dotnet test Tests/SailNexus.Tests.E2E.csproj \
            --filter "$test_filter" \
            --configuration Release \
            --logger "trx;LogFileName=e2e-test-results.trx" \
            --logger "console;verbosity=detailed" \
            --results-directory "$E2E_ARTIFACTS_PATH" \
            ${extra_args[@]+"${extra_args[@]}"} 2>&1 | tee "$log_file" &
        test_pid=$!

        # Watchdog: if log file hasn't grown in 5 minutes, the test process
        # is hung on a Playwright/Firefox call that never returns. Kill it
        # so the suite produces a partial TRX instead of stalling forever.
        (
            # 10 min — the watchdog kills the WHOLE dotnet test
            # process group (xunit can't be told to skip a single
            # scenario from outside), so firing it ends the suite.
            # Keep it loose so it only fires for genuinely-stuck runs;
            # rely on per-call WaitHelper.RunWithHardTimeoutAsync
            # primitives + AfterScenario MarkBrowserInvalid for
            # per-scenario fail-fast inside the suite.
            stale_seconds=1800
            while kill -0 "$test_pid" 2>/dev/null; do
                sleep 30
                last_mtime=$(stat -c "%Y" "$log_file" 2>/dev/null || echo 0)
                now=$(date +%s)
                if [[ $((now - last_mtime)) -gt $stale_seconds ]]; then
                    echo ">> WATCHDOG: dotnet test log stale ${stale_seconds}s+, killing pid=$test_pid (group)" >&2
                    # Kill the WHOLE process group, not just the immediate
                    # child. dotnet test spawns children (testhost, vstest);
                    # killing only the parent leaves them as zombies and
                    # the parent waits forever. -- before the negated PID
                    # tells kill to interpret it as a process group ID.
                    kill -TERM -- "-$test_pid" 2>/dev/null || true
                    pkill -TERM -P "$test_pid" 2>/dev/null || true
                    sleep 10
                    kill -KILL -- "-$test_pid" 2>/dev/null || true
                    pkill -KILL -P "$test_pid" 2>/dev/null || true
                    kill -KILL "$test_pid" 2>/dev/null || true
                    break
                fi
            done
        ) &
        wd_pid=$!

        wait "$test_pid" || rc=$?
        kill "$wd_pid" 2>/dev/null || true
        wait "$wd_pid" 2>/dev/null || true
        rm -f "$log_file"

        # Tear containers down but PRESERVE volumes. The sqlserver-e2e
        # volume holds the bootstrapped LlmModelFiles / ManagedLlmInstances
        # / LlmServers rows; preserving them lets the next `test`
        # invocation skip the full bootstrap (idempotent — the bootstrap
        # detects existing instances and just StartAsync's them, which
        # adopts the still-running llama-server siblings within ~3s
        # instead of paying the full ~60s spawn cost). To force a cold
        # boot, run `./scripts/e2e-stack.sh reset` (existing path that
        # already wipes volumes with explicit confirmation).
        echo ">> shard ${SHARD_ID}: tearing stack down (test exit=$rc) — preserving volumes"
        compose down
        # Reap AFTER compose down so the running-shard check sees the
        # accurate post-teardown state.
        maybe_reap_managed_llama
        exit $rc
        ;;
    *)
        echo "unknown command: $cmd" >&2
        echo "usage: $0 {up|down|status|logs [svc]|test [-- extra dotnet args]}" >&2
        exit 2
        ;;
esac
