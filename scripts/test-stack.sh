#!/usr/bin/env bash
# SailNexus integration-test stack wrapper. Brings up
# docker-compose.test.yml ON DEMAND (project name `sailnexus-test` so it
# can never collide with the `sailnexus` dev project), runs whatever you
# ask, and tears the stack down again. The test stack is NOT a 24/7
# resident — it lives only for the duration of `up` → `down`.
#
# Same ports as the dev stack (1433/6379/6333/8001/8191) — this is a
# deliberate lockout: you can't run dev and test simultaneously, which
# matches the user's "don't run shit we don't need" mandate.
#
# Usage:
#   scripts/test-stack.sh up     # bring stack up + wait healthy
#   scripts/test-stack.sh down   # tear stack down + wipe volumes
#   scripts/test-stack.sh status # ps + resource usage
#   scripts/test-stack.sh logs [svc]
#   scripts/test-stack.sh test [-- extra dotnet test args]
#       # up → run Category=Integration → down (regardless of test outcome)
#
# Network:
#   The compose file attaches python-scraper-test to the external
#   `sailnexus-llm` network so any managed-LLM siblings that integration
#   tests spawn (via DockerRuntime) reach python-scraper-test by
#   container DNS, same as in prod. This script creates that network
#   idempotently before `up`.

set -euo pipefail

cd "$(dirname "$0")/.."

PROJECT="sailnexus-test"
COMPOSE_FILE="docker-compose.test.yml"
LLM_NET="sailnexus-llm"

# shellcheck source=./_stack-lock.sh
source "$(dirname "$0")/_stack-lock.sh"

ensure_llm_network() {
    if ! docker network inspect "$LLM_NET" >/dev/null 2>&1; then
        echo ">> creating docker network '$LLM_NET'"
        docker network create "$LLM_NET" >/dev/null
    fi
}

# Atomic stack mutex — host ports were shifted so test/dev *could*
# theoretically coexist, but they still share the external
# `sailnexus-llm` network and the managed-LLM container namespace, so
# two backends adopt+kill the same llama-server siblings. The historic
# `guard_against_dev_collision` stub was a no-op and let this race
# happen unchecked. Restore the mutex via the shared library.
guard_against_dev_collision() {
    acquire_stack_lock sailnexus-test || exit $?
}

compose() {
    docker compose -p "$PROJECT" -f "$COMPOSE_FILE" "$@"
}

# Reap every managed-LLM sibling — anything DockerRuntime spawned with
# the canonical `com.sailnexus.managed=true` label. Mirrors
# dev.sh::stop_managed_llama. We force-remove (not just stop) because
# DockerRuntime's CreateContainer doesn't pass --rm, so a stopped
# sibling stays as an exited husk holding its name + IP. Idempotent —
# does nothing if no labelled containers exist.
#
# Called from up/down/test so a leak in any one path can never persist
# across runs.
stop_managed_llama() {
    local ids
    ids=$(docker ps -aq --filter "label=com.sailnexus.managed=true" 2>/dev/null || true)
    if [[ -n "$ids" ]]; then
        local count
        count=$(echo "$ids" | wc -l)
        echo ">> reaping $count managed-LLM sibling(s)"
        docker rm -f $ids >/dev/null 2>&1 || true
    fi
}

cmd="${1:-up}"
shift || true

case "$cmd" in
    up)
        guard_against_dev_collision
        ensure_llm_network
        # Defensive: a previous run that crashed mid-test could have
        # left LLM siblings on the sailnexus-llm network. Reap before
        # bringing the stack up so the new run starts clean.
        stop_managed_llama
        compose up -d --wait
        echo ">> test stack healthy. Tear down with: $0 down"
        ;;
    down)
        # Reap LLM siblings BEFORE compose down — they're attached to
        # the external sailnexus-llm network, and we want them gone
        # before any network teardown semantics run. Then bring down
        # the test compose project.
        # NEVER pass --remove-orphans here. Project isolation makes that
        # unnecessary, and adding it has historically collapsed dev
        # containers into the test project and wiped them.
        stop_managed_llama
        compose down -v
        release_stack_lock sailnexus-test
        echo ">> test stack down, volumes wiped."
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
        stack_lock_describe sailnexus-e2e
        stack_lock_describe sailnexus-test
        ;;
    logs)
        compose logs --no-follow --no-log-prefix --tail=500 "$@"
        ;;
    test)
        guard_against_dev_collision
        # Release our lock on ANY exit from the test path. The `compose
        # down` at the end bypasses `test-stack.sh down`, so the lock
        # would otherwise leak when `test` exits.
        trap 'release_stack_lock sailnexus-test' EXIT INT TERM
        ensure_llm_network
        stop_managed_llama
        compose up -d --wait

        echo ">> running Category=Integration tests"
        # Always tear down even if tests fail — that's the whole point.
        # Pass -- to forward extra args to dotnet test.
        rc=0
        dotnet test SailNexus.ci.slnf \
            --filter "Category=Integration" \
            --configuration Release \
            --logger "trx;LogFileName=integration-test-results.trx" \
            --logger "console;verbosity=normal" \
            --results-directory ./TestResults/Integration \
            "$@" || rc=$?

        echo ">> tearing test stack down"
        # Reap any LLM siblings the test process spawned via
        # DockerRuntime before tearing the compose stack — same order
        # as `down`, same reason.
        stop_managed_llama
        compose down -v
        exit $rc
        ;;
    *)
        echo "unknown command: $cmd" >&2
        echo "usage: $0 {up|down|status|logs [svc]|test [-- extra dotnet test args]}" >&2
        exit 2
        ;;
esac
