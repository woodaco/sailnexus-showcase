#!/usr/bin/env bash
# SailNexus dev orchestrator. The whole stack is containerized — backend,
# python-scraper, SQL, Redis, Qdrant, FlareSolverr. Nothing auto-starts on
# host reboot; the stack lives only while this script has brought it up.
#
# Usage:
#   scripts/dev.sh up          # build (if needed) + start + follow logs
#   scripts/dev.sh start       # start without attaching to logs
#   scripts/dev.sh stop        # stop ALL containers (keeps volumes)
#   scripts/dev.sh down        # stop + remove containers (keeps volumes)
#   scripts/dev.sh status      # show per-service state + resource usage
#   scripts/dev.sh logs [svc]  # show recent logs (500 lines, non-blocking)
#   scripts/dev.sh logs-follow [svc] # follow logs interactively
#   scripts/dev.sh rebuild     # force-rebuild the backend image
#   scripts/dev.sh clear-data     # call the admin reset-all HTTP endpoint (fast, no container churn)
#   scripts/dev.sh reset-volumes  # wipe SQL + Redis + Qdrant volumes, KEEP llm-models
#   scripts/dev.sh nuke           # wipe EVERY volume including llm-models (GGUFs)
#   scripts/dev.sh fresh          # reset-volumes + up + wait-healthy + verify-clean
#   scripts/dev.sh verify-clean   # query /api/admin/database/verify-clean
#   scripts/dev.sh shell          # interactive bash inside the backend container
#   scripts/dev.sh walkers [verify] # provision + prove the Free/Pro/Admin walker
#                                 # identities (scripts/dev-walkers.sh)
#
# The `sailnexus-llm` network is external to compose (the backend orchestrator
# also ensures it idempotently), so this script creates it up front.
#
# Idle auto-stop: `up` and `start` arm scripts/dev-idle-watchdog.sh which
# auto-runs `dev.sh stop` after DEV_IDLE_TIMEOUT_MIN (default 30) minutes
# of low CPU activity on user-driven containers (backend, frontend,
# python-scraper). Set DEV_IDLE_DISABLE=1 to opt out.

set -euo pipefail

cd "$(dirname "$0")/.."

COMPOSE="docker compose"
NET="sailnexus-llm"

# shellcheck source=./_stack-lock.sh
source "$(dirname "$0")/_stack-lock.sh"

ensure_network() {
    if ! docker network inspect "$NET" >/dev/null 2>&1; then
        echo ">> creating docker network '$NET'"
        docker network create "$NET" >/dev/null
    fi
}

# Stop every managed llama-server container the orchestrator spawned. They
# sit on the shared network with restart policies inherited from the Docker
# daemon defaults; without explicit cleanup they keep consuming GPU / RAM
# after `stop`/`down`. Matches the `com.sailnexus.managed=true` label the
# DockerRuntime stamps at spawn time.
# Launch the idle-watchdog detached from this shell. It samples CPU on
# user-driven containers every minute and runs `dev.sh stop` after a
# sustained idle window (default 30min). setsid + nohup keeps it alive
# past the parent shell. Set DEV_IDLE_DISABLE=1 to skip.
start_idle_watchdog() {
    if [[ "${DEV_IDLE_DISABLE:-0}" == "1" ]]; then
        return 0
    fi
    # Don't spawn a second watchdog on top of an existing one.
    if pgrep -f "dev-idle-watchdog.sh" >/dev/null 2>&1; then
        return 0
    fi
    setsid nohup "$(dirname "$0")/dev-idle-watchdog.sh" \
        >/tmp/sailnexus-idle-watchdog.log 2>&1 < /dev/null &
    disown 2>/dev/null || true
    echo ">> idle watchdog armed (auto-stop after ${DEV_IDLE_TIMEOUT_MIN:-30}min idle; tail /tmp/sailnexus-idle-watchdog.log)"
}

stop_managed_llama() {
    # `docker ps -aq` (not `-q`) so exited managed-LLM siblings — which
    # still carry the `com.docker.compose.project=sailnexus` label and
    # therefore pin the stack mutex — are also reaped. `docker rm -f`
    # (not `stop`) because DockerRuntime's CreateContainer doesn't pass
    # --rm, so stopped siblings would otherwise linger as exited husks.
    # Matches the e2e/test stack wrappers.
    local ids
    ids=$(docker ps -aq --filter "label=com.sailnexus.managed=true" 2>/dev/null || true)
    if [[ -n "$ids" ]]; then
        echo ">> reaping $(echo "$ids" | wc -l) managed llama-server container(s)"
        docker rm -f $ids >/dev/null 2>&1 || true
    fi
}

# Atomic stack mutex — tears down sailnexus-e2e / sailnexus-test if
# either has any containers (running, stopped, or `Created` from a
# `docker compose run` leftover). See scripts/_stack-lock.sh for why
# label-based detection beats the historic `docker ps | grep backend`
# form.
ensure_other_stack_down() {
    acquire_stack_lock sailnexus || exit $?
}


# Poll the frontend until Vite actually serves a response, then open it
# in the default browser.
#
# Why this is more than a one-liner: when invoked from a VS Code task,
# the subprocess does NOT inherit DBUS_SESSION_BUS_ADDRESS. xdg-open on
# CachyOS (and any modern systemd/Wayland distro) resolves to
# `firefox.desktop` via the x-scheme-handler system, which dispatches
# the open request over the session D-Bus. With no bus address, that
# dispatch fails silently in a forked child after xdg-open has already
# exited 0 — which is exactly the "script says it opened but no window
# appeared" bug we hit.
#
# Fix: deterministically set the systemd-user bus socket at
# /run/user/$UID/bus before invoking xdg-open. Also re-export DISPLAY
# and XDG_RUNTIME_DIR for completeness.
open_browser_when_ready() {
    # Browser auto-open is OPT-IN. The terminal `dev.sh up` / `dev.sh start`
    # path no longer launches a browser by default — that was unwanted
    # when starting the stack outside a debug session. F5 / VS Code's
    # "Stack: Up" task explicitly sets SAILNEXUS_OPEN_BROWSER=1 so the
    # debug flow still gets browser-launch-after-ready.
    #
    # Backwards-compat: the old SAILNEXUS_HEADLESS=1 / HEADLESS=1 /
    # BROWSER=none knobs still skip the readiness wait + browser open
    # entirely.
    if [ "${SAILNEXUS_HEADLESS:-0}" = "1" ] \
       || [ "${HEADLESS:-0}" = "1" ] \
       || [ "${BROWSER:-}" = "none" ] \
       || [ "${AUTONOMY_HEADLESS:-0}" = "1" ]; then
        return 0
    fi

    if [ "${SAILNEXUS_OPEN_BROWSER:-0}" != "1" ]; then
        # Default: don't open a browser, don't even wait for readiness.
        # The compose `--wait` (when used) already gates on healthchecks;
        # any other caller can poll `/api/health/live` themselves.
        return 0
    fi

    # Wait for backend + frontend before opening. python-scraper is NOT
    # gated because its cold-start (playwright + crawl4ai + model init)
    # takes several minutes and the frontend's initial render doesn't
    # need it — pages that DO call into python will show their own
    # loading state once python catches up. Backend is gated because
    # the login flow hits /api/auth immediately on first render, and
    # racing that was the "had to refresh the page" bug.
    # Robust readiness:
    #   1. backend /api/health/live AND frontend / both return 200.
    #   2. Additionally, backend must satisfy a REAL first-render call
    #      (/api/subscription/plans — public, cached, hits EF + DP
    #      encryption path). This is what was failing when the browser
    #      opened "too early" — /api/health/live goes green the instant
    #      the socket listens, before the request pipeline has compiled
    #      its first EF query and warmed the subscription cache.
    #   3. Both must stay 200 across a 2-second settle window so we
    #      don't race with `dotnet watch` mid-restart.
    echo ">> waiting for backend + frontend ..."
    local be fe sub
    local settle=0
    for _ in $(seq 1 180); do
        be=$(curl -fsS -o /dev/null -w '%{http_code}' --max-time 3 http://localhost:7107/api/health/live         2>/dev/null || echo 000)
        sub=$(curl -fsS -o /dev/null -w '%{http_code}' --max-time 5 http://localhost:7107/api/subscription/plans  2>/dev/null || echo 000)
        fe=$(curl -fsS -o /dev/null -w '%{http_code}' --max-time 3 http://localhost:3456/                         2>/dev/null || echo 000)
        # Additionally require the SailNexus binary (not just dotnet-watch
        # or dotnet-run) to have a PID in the backend container. HTTP can
        # briefly 200 while `dotnet watch` is mid-restart (first request
        # after a file save goes through an intermediate proxy state),
        # and if VS Code's F5 vsdbg attach races that window it dies with
        # "No process with the specified name is currently running"
        # because the processName filter ("SailNexus") returns zero. Only
        # a live binary PID proves the attach target is actually there.
        local pid_ok=0
        if $COMPOSE exec -T backend pgrep -x SailNexus >/dev/null 2>&1; then
            pid_ok=1
        fi
        if [ "$be" = "200" ] && [ "$sub" = "200" ] && [ "$fe" = "200" ] && [ "$pid_ok" = "1" ]; then
            settle=$((settle + 1))
        else
            settle=0
        fi
        if [ "$settle" -ge 2 ]; then
            local url="http://localhost:3456"
            echo ">> ready (backend=$be subs=$sub frontend=$fe SailNexus-pid=✓, stable for 2 polls) — opening $url"

            export DBUS_SESSION_BUS_ADDRESS="${DBUS_SESSION_BUS_ADDRESS:-unix:path=/run/user/$(id -u)/bus}"
            export DISPLAY="${DISPLAY:-:0}"
            : "${XDG_RUNTIME_DIR:=/run/user/$(id -u)}"
            export XDG_RUNTIME_DIR

            # Prefer $BROWSER override; otherwise xdg-open on Linux,
            # open on macOS, cmd.exe /c start on Windows/WSL. setsid
            # detaches the child from the controlling terminal so VS
            # Code reusing the task terminal can't reap it.
            if   [ -n "${BROWSER:-}" ]        ; then setsid "$BROWSER" "$url" >/dev/null 2>&1 < /dev/null &
            elif command -v xdg-open >/dev/null 2>&1; then setsid xdg-open "$url" >/dev/null 2>&1 < /dev/null &
            elif command -v open     >/dev/null 2>&1; then open "$url" >/dev/null 2>&1 &
            elif command -v cmd.exe  >/dev/null 2>&1; then cmd.exe /c start "$url" >/dev/null 2>&1 &
            else echo ">> no browser launcher available; open $url manually"; fi
            return 0
        fi
        sleep 1
    done
    echo ">> backend + frontend did not stabilize at 200 within 180s — browser not opened"
    echo "   last seen: backend=${be:-000} subs=${sub:-000} frontend=${fe:-000}"
    echo "   follow logs:   ./scripts/dev.sh logs-follow backend"
}

cmd="${1:-up}"
shift || true

case "$cmd" in
    up)
        ensure_other_stack_down
        ensure_network
        $COMPOSE up -d --build
        start_idle_watchdog
        open_browser_when_ready
        echo ">> stack up. showing recent logs (Ctrl-C leaves containers running — run '$0 stop' to shut down)"
        $COMPOSE logs --no-follow --tail=50 backend python-scraper
        ;;
    start)
        ensure_other_stack_down
        ensure_network
        $COMPOSE up -d --build
        # Launch the crash-watchdog detached from this shell. It blocks
        # on `docker wait backend` and tears the stack down if the
        # backend dies for any reason — covers the gap where VS Code's
        # postDebugTask doesn't fire (process-exit vs user-disconnect).
        # setsid + nohup means it outlives this task terminal.
        setsid nohup "$(dirname "$0")/dev-watchdog.sh" \
            >/tmp/sailnexus-watchdog.log 2>&1 < /dev/null &
        disown 2>/dev/null || true
        start_idle_watchdog
        # Browser open runs BEFORE the "stack up" line so VS Code's
        # preLaunchTask endsPattern only triggers once the browser has
        # been launched (or timed out). This keeps the F5 flow coherent:
        # stack → browser → attach.
        open_browser_when_ready
        echo ">> stack up. run '$0 logs' to tail or '$0 stop' to shut down"
        ;;
    stop)
        # Kill the crash-watchdog AND idle-watchdog FIRST so neither
        # observes the backend going down and tries to react. Order
        # matters — pkill -f matches both names; idle watchdog's
        # `exec dev.sh stop` shouldn't recurse because we kill it here
        # before stopping containers.
        pkill -f "dev-idle-watchdog.sh" 2>/dev/null || true
        pkill -f "dev-watchdog.sh" 2>/dev/null || true
        stop_managed_llama
        $COMPOSE stop
        release_stack_lock sailnexus
        echo ">> stack stopped. volumes retained. '$0 start' brings it back."
        ;;
    down)
        pkill -f "dev-idle-watchdog.sh" 2>/dev/null || true
        pkill -f "dev-watchdog.sh" 2>/dev/null || true
        stop_managed_llama
        $COMPOSE down
        release_stack_lock sailnexus
        echo ">> containers removed. volumes retained. '$0 up' rebuilds and starts."
        ;;
    status)
        $COMPOSE ps
        echo
        docker stats --no-stream --format "table {{.Name}}\t{{.CPUPerc}}\t{{.MemUsage}}" \
            $($COMPOSE ps -q 2>/dev/null) 2>/dev/null || true
        echo
        echo "Stack locks:"
        stack_lock_describe sailnexus
        stack_lock_describe sailnexus-e2e
        stack_lock_describe sailnexus-test
        ;;
    pytest)
        # Sanctioned one-shot wrapper around `docker compose run` for the
        # python-scraper service. Goes through the stack mutex so an
        # ad-hoc pytest invocation can't silently bring up dev infra
        # alongside a running e2e/test stack (the failure mode that
        # spawned the original mutex work).
        #
        # Usage: ./scripts/dev.sh pytest [pytest args...]
        # Common: ./scripts/dev.sh pytest tests/anti_bot -q
        ensure_other_stack_down
        ensure_network
        echo ">> dev.sh pytest — bringing up python-scraper with --no-deps"
        # We hold the lock for the duration of the one-shot. --no-deps
        # so we don't accidentally start sqlserver/redis/qdrant/flaresolverr
        # for a pure unit-test invocation.
        $COMPOSE run --rm --no-deps \
            -e PYTHON_TEST_MODE=true \
            python-scraper python -m pytest "$@"
        rc=$?
        # Release the lock if no other dev container is still up. The
        # `docker compose run --rm` doesn't pull up deps with --no-deps,
        # but the `dev.sh start` path might have already established a
        # full stack — in that case keep the lock since the user is
        # still doing dev work.
        if ! _stack_has_containers sailnexus; then
            release_stack_lock sailnexus
        fi
        exit "$rc"
        ;;
    logs)
        $COMPOSE logs --no-follow --no-log-prefix --tail=500 "$@"
        ;;
    logs-follow)
        $COMPOSE logs --follow --no-log-prefix "$@"
        ;;
    rebuild)
        $COMPOSE build --no-cache backend
        $COMPOSE up -d backend
        ;;
    clear-data)
        # Fast path: hit the admin HTTP endpoint. No container churn, no model
        # re-download. Requires an admin user + a token pre-staged at
        # ~/.config/sailnexus/dev-admin-token (the frontend login page writes
        # an equivalent to localStorage; grab it from DevTools once).
        token_file="${SAILNEXUS_ADMIN_TOKEN_FILE:-$HOME/.config/sailnexus/dev-admin-token}"
        if [[ ! -f "$token_file" ]]; then
            echo ">> no admin token at $token_file"
            echo "   Log into http://localhost:3456 as SuperAdmin, copy the"
            echo "   JWT out of localStorage, and save it to that file."
            exit 1
        fi
        token="$(cat "$token_file")"
        echo ">> POST /api/admin/database/reset-all"
        curl -fsS -X POST http://localhost:7107/api/admin/database/reset-all \
            -H "Authorization: Bearer $token" \
            -H "Content-Type: application/json" \
            --max-time 300 | jq . || { echo "reset-all failed"; exit 1; }
        echo ">> verifying..."
        curl -fsS http://localhost:7107/api/admin/database/verify-clean \
            -H "Authorization: Bearer $token" | jq .
        ;;
    reset-volumes)
        # Wipe only the data-bearing volumes. Keeps sailnexus_llm-models
        # (tens of GB of GGUFs) so a fresh dev loop doesn't require a
        # 30-minute redownload.
        echo ">> removing SQL + Redis + Qdrant volumes — llm-models KEPT"
        read -p "  type 'reset-volumes' to confirm: " confirm
        [[ "$confirm" == "reset-volumes" ]] || { echo "cancelled"; exit 1; }
        stop_managed_llama
        $COMPOSE down
        docker volume rm \
            sailnexus_sqlserver-data \
            sailnexus_redis-data \
            sailnexus_qdrant-data \
            2>/dev/null || true
        echo ">> volumes removed. run '$0 up' to bring the stack back."
        ;;
    nuke)
        echo ">> WARNING: this removes ALL volumes (DB, MODELS, NuGet cache)"
        echo ">>          you will redownload every GGUF on next startup"
        read -p "  type 'nuke' to confirm: " confirm
        [[ "$confirm" == "nuke" ]] || { echo "cancelled"; exit 1; }
        stop_managed_llama
        $COMPOSE down -v
        ;;
    fresh)
        # One-shot: data-volumes wipe → up → wait healthy → verify-clean.
        ensure_other_stack_down
        echo ">> fresh dev state — wiping data volumes (llm-models kept)"
        stop_managed_llama
        $COMPOSE down
        docker volume rm \
            sailnexus_sqlserver-data \
            sailnexus_redis-data \
            sailnexus_qdrant-data \
            2>/dev/null || true
        ensure_network
        $COMPOSE up -d --build
        echo ">> waiting for backend to settle..."
        for _ in $(seq 1 180); do
            code=$(curl -fsS -o /dev/null -w '%{http_code}' --max-time 3 \
                http://localhost:7107/api/health/live 2>/dev/null || echo 000)
            [[ "$code" == "200" ]] && break
            sleep 1
        done
        echo ">> stack up — data stores are empty (Program.cs startup seed will populate)"
        ;;
    verify-clean)
        token_file="${SAILNEXUS_ADMIN_TOKEN_FILE:-$HOME/.config/sailnexus/dev-admin-token}"
        [[ -f "$token_file" ]] || { echo "no admin token at $token_file"; exit 1; }
        curl -fsS http://localhost:7107/api/admin/database/verify-clean \
            -H "Authorization: Bearer $(cat "$token_file")" | jq .
        ;;
    shell)
        $COMPOSE exec backend bash
        ;;
    walkers)
        exec "$(dirname "$0")/dev-walkers.sh" "$@"
        ;;
    *)
        echo "unknown command: $cmd"
        echo "usage: $0 {up|start|stop|down|status|logs|logs-follow|rebuild|clear-data|reset-volumes|nuke|fresh|verify-clean|shell|walkers}"
        exit 1
        ;;
esac
