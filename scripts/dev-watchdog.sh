#!/usr/bin/env bash
# Background watchdog: blocks on `docker wait backend` until the backend
# container exits for ANY reason (crash, SIGKILL, docker stop, host reboot,
# VS Code window close killing orphaned containers), then runs
# `scripts/dev.sh stop` to tear the rest of the stack down.
#
# Why this exists: VS Code's `postDebugTask` only fires on user-initiated
# stop (Shift-F5 / red button), NOT when the debugged process dies on its
# own. Without this watchdog, a crashed backend leaves python-scraper,
# frontend, SQL, Redis, Qdrant, FlareSolverr and spawned llama-server
# containers running and consuming resources indefinitely.
#
# Launched by the F5 preLaunchTask chain (.vscode/tasks.json: "Stack: Up")
# via `setsid` so it survives the task terminal being reused. It
# self-terminates once `dev.sh stop` completes (containers gone →
# subsequent docker-wait returns immediately → loop exits).

set -eu

cd "$(dirname "$0")/.."

# If there's already a watchdog running, don't start another. Match by
# the script's basename in /proc to avoid fragile pgrep regex on arg
# strings (which differ between bash invocations).
already_running() {
    local my_pid=$$
    local found
    found=$(pgrep -f "dev-watchdog.sh" 2>/dev/null | grep -v "^$my_pid$" || true)
    [ -n "$found" ]
}

if already_running; then
    echo "[watchdog] another watchdog already running — exiting"
    exit 0
fi

echo "[watchdog] arming — will teardown stack when 'backend' container exits"

# `docker wait` blocks until the container exits, then prints its exit
# code. If the container doesn't exist yet, wait for it to appear.
while true; do
    if docker inspect backend >/dev/null 2>&1; then
        exit_code=$(docker wait backend 2>/dev/null || echo "gone")
        echo "[watchdog] backend container exited (code=$exit_code) — tearing down stack"
        break
    fi
    sleep 2
done

"$(dirname "$0")/dev.sh" stop || true
echo "[watchdog] stack torn down"
