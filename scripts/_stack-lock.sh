#!/usr/bin/env bash
# Coordination layer for the three SailNexus compose stack FAMILIES.
#
# Three docker-compose project families coexist:
#   - sailnexus       (dev)         — docker-compose.yml
#   - sailnexus-e2e   (E2E suite)   — docker-compose.e2e.yml
#   - sailnexus-test  (integration) — docker-compose.test.yml
#
# Within the `sailnexus-e2e` family, multiple SHARDS can run in parallel
# — projects named `sailnexus-e2e-1`, `sailnexus-e2e-2`, ... (one per
# concurrent e2e suite shard, see scripts/e2e-shard.sh). They share the
# external `sailnexus-llm` network with each other, but each shard has
# its own private bridge network, container namespace, and host-port
# offset, so they don't collide. The cross-FAMILY mutex still applies
# to the family as a whole: no dev stack while any e2e shard is up.
#
# Families share the external `sailnexus-llm` network and the managed-LLM
# container namespace; on the dev/test pair they share host ports too.
# Running two FAMILIES at once = port collisions, reconciler thrash,
# GPU/RAM contention, confused fixture state. Only ONE family may be up.
#
# The original mutex (label-based detection + unconditional teardown of
# the other stack) was too aggressive: any CI run on the self-hosted
# runner would nuke the developer's dev stack mid-investigation. This
# layer adds intent + queueing so that:
#
#   - The developer doing dev work is never silently kicked off their
#     own machine — CI WAITS for them to finish.
#   - CI runs serialise behind each other automatically.
#   - Multiple CI runs queued on the runner all see the same lock and
#     execute in turn without trampling each other's state.
#   - Stale locks from crashed processes are auto-reaped (PID-validated).
#   - E2E shards within the same family coexist: shard 1 sees shard 2
#     as part of the same family and does NOT try to tear it down.
#
# Source this from every stack wrapper and call:
#
#   acquire_stack_lock <my-project>     # blocks until other FAMILIES gone,
#                                       # writes a lock file claiming the slot.
#                                       # <my-project> may be a shard name
#                                       # (e.g. sailnexus-e2e-2) — the family
#                                       # is derived automatically and other
#                                       # shards in the same family are
#                                       # tolerated as siblings.
#   release_stack_lock <my-project>     # called from `down`/`stop`
#
# The mode (dev vs ci) is auto-detected from $CI / $GITHUB_ACTIONS.

# Lock files live under /run/lock when writable (cleared on reboot,
# survives crashes), else /tmp. STACK_LOCK_DIR overrides for tests.
_stack_lock_dir() {
    if [[ -n "${STACK_LOCK_DIR:-}" ]]; then
        mkdir -p "$STACK_LOCK_DIR"
        echo "$STACK_LOCK_DIR"
        return
    fi
    if [[ -w /run/lock ]]; then
        echo /run/lock
        return
    fi
    # /run/lock not writable (e.g. non-root in some distros). Fall back
    # to /tmp — survives within the boot session, gets cleared on reboot.
    echo /tmp
}

# Per-user lock file name. Necessary because /tmp has the sticky bit
# set: a file created by `gh-runner` during a CI run can NOT be removed
# or truncated by `woodaco` during a subsequent local dev.sh start, even
# if we chmod 0666 the file — sticky-bit cleanup is owner-or-root only.
# Cross-user detection happens through `_stack_lock_files` (glob across
# all users for a given project).
#
# The <project> arg is the FULL project name including any shard suffix
# (e.g. sailnexus-e2e-2). Each shard gets its own lock file so two
# concurrent shards don't tread on each other's claim, while still
# being recognised as the same FAMILY by the cross-family mutex check.
_stack_lock_file() {
    echo "$(_stack_lock_dir)/sailnexus-${USER:-$(id -un)}-$1.lock"
}

# Map a project name to its family. Multi-shard projects fold their
# trailing `-N` shard suffix into the family name; single-instance
# families are unchanged.
#
#   sailnexus            → sailnexus
#   sailnexus-e2e        → sailnexus-e2e
#   sailnexus-e2e-1      → sailnexus-e2e
#   sailnexus-e2e-42     → sailnexus-e2e
#   sailnexus-test       → sailnexus-test
#   sailnexus-test-1     → sailnexus-test    (defensive — no shards today)
_stack_family() {
    local p="$1"
    if [[ "$p" =~ ^(sailnexus-e2e|sailnexus-test)-[0-9]+$ ]]; then
        echo "${BASH_REMATCH[1]}"
    else
        echo "$p"
    fi
}

# Find every lock file for <project>, across every user who has ever
# brought the stack up on this host. Glob is robust against the
# per-user filename suffix.
_stack_lock_files() {
    local project="$1"
    local dir
    dir=$(_stack_lock_dir)
    # Use bash glob via shopt nullglob so the function returns empty
    # when no matches, instead of the literal pattern string. Guard
    # the printf so we don't emit a single blank line for an empty
    # array (printf with no positional args still expands the format
    # once, which mapfile would read as one entry).
    local files=()
    shopt -s nullglob
    files=("$dir"/sailnexus-*-"$project".lock)
    shopt -u nullglob
    if [[ "${#files[@]}" -gt 0 ]]; then
        printf '%s\n' "${files[@]}"
    fi
}

# Mode of THIS invocation. CI heuristic intentionally generous — GitHub
# Actions sets both $CI and $GITHUB_ACTIONS; we also honour an explicit
# override for ad-hoc CI-like wrappers.
_stack_mode() {
    if [[ "${STACK_FORCE_CI:-0}" == "1" ]] \
        || [[ "${CI:-}" == "true" ]] \
        || [[ -n "${GITHUB_ACTIONS:-}" ]]; then
        echo ci
    else
        echo dev
    fi
}

# Read a key=value pair from a lock file.
_stack_lock_field() {
    local file="$1" key="$2"
    [[ -r "$file" ]] || return 1
    grep -E "^${key}=" "$file" 2>/dev/null | tail -1 | cut -d= -f2-
}

# Returns the lock-file MODE for <project> (dev | ci | "") by reading
# any per-user lock file that exists for this project. Mode is the
# only field that affects policy.
#
# The earlier design used a PID + `kill -0` liveness check. That broke
# immediately: the wrapper exits the moment `docker compose up` returns,
# so the lock's PID was dead within seconds even though the stack was
# fully up. Every mutex check classified the lock as stale.
#
# Container presence is the real ground-truth liveness signal —
# `_stack_has_containers` — and the lock file is purely metadata about
# intent. So instead of "is this lock alive?" we just ask "what mode
# did the operator/CI declare when they brought this stack up?"
_stack_lock_mode() {
    local project="$1"
    local lock_files=()
    mapfile -t lock_files < <(_stack_lock_files "$project")
    local f m
    for f in "${lock_files[@]}"; do
        m=$(_stack_lock_field "$f" mode 2>/dev/null || true)
        if [[ -n "$m" ]]; then
            echo "$m"
            return 0
        fi
    done
    return 0  # unknown
}

# Print a human-friendly description of every user's lock for a project.
# Cross-user visibility matters on the self-hosted runner — gh-runner's
# locks live alongside the operator's, and the status output should
# show both. Liveness is derived from `_stack_has_containers(project)`,
# not from anything in the lock file itself.
stack_lock_describe() {
    local project="$1"
    local lock_files=()
    mapfile -t lock_files < <(_stack_lock_files "$project")
    local containers_status
    if _stack_has_containers "$project"; then
        containers_status='alive — containers up'
    else
        containers_status='STALE — no containers; lock file leaked from a crashed `down`'
    fi
    if [[ "${#lock_files[@]}" -eq 0 ]]; then
        if _stack_has_containers "$project"; then
            echo "  $project: <no lock file but containers exist — legacy state>"
        else
            echo "  $project: <unlocked>"
        fi
        return
    fi
    local f pid started mode owner
    for f in "${lock_files[@]}"; do
        pid=$(_stack_lock_field "$f" pid)
        started=$(_stack_lock_field "$f" started)
        mode=$(_stack_lock_field "$f" mode)
        owner=$(stat -c '%U' "$f" 2>/dev/null || echo '?')
        echo "  $project: owner=$owner started-pid=$pid mode=$mode started=$started ($containers_status)"
    done
}

# Does <project> have ANY container — running, exited, or created?
# Used as a secondary check after the lock-file check, to catch
# direct `docker compose run` invocations that bypassed the lock.
#
# Accepts either a FAMILY name (sailnexus-e2e) or a specific SHARD
# project (sailnexus-e2e-2). Family names match every shard in the
# family by enumerating all containers and matching their
# com.docker.compose.project label against `^<family>(-[0-9]+)?$`.
# Shard names match exactly.
#
# Excludes managed-LLM siblings: DockerRuntime stamps them with the
# parent backend's `com.docker.compose.project` so they group under it
# in `docker compose ps`, but they're a separate lifecycle concern. A
# leaked llama-server must not pin the stack mutex.
#
# Implementation note: the previous version piped through `grep -q .`,
# which exits on the first match and SIGPIPEs the upstream `echo`. Under
# `set -o pipefail` (enabled in every caller) that broken-pipe write
# error made the whole pipeline return non-zero — i.e. "no containers"
# even when containers existed. Read into an array and count instead so
# every branch produces a deterministic return code.
_stack_has_containers() {
    local project="$1"
    local cids=()

    # RUNNING containers only. Every compose service is `restart: "no"`,
    # so a reboot (or a killed CI run) leaves the whole stack Exited but
    # still listed by `docker ps -a`. Counting those as a live stack made
    # CI wait its full four-hour budget on 2026-09-06 for an E2E stack
    # that had been dead for 29 hours. Exited leftovers are reaped by
    # _stack_reap_dead before the mutex decides anything.
    if [[ "$project" =~ -[0-9]+$ ]]; then
        # Specific shard — exact label match.
        mapfile -t cids < <(docker ps -q \
            --filter "label=com.docker.compose.project=${project}" \
            2>/dev/null)
    else
        # Family — enumerate all containers and filter by project name
        # in bash (Docker's label filter doesn't support prefix matches).
        local all_cids=() cid proj
        mapfile -t all_cids < <(docker ps -q 2>/dev/null)
        for cid in "${all_cids[@]}"; do
            [[ -z "$cid" ]] && continue
            proj=$(docker inspect -f '{{ index .Config.Labels "com.docker.compose.project" }}' "$cid" 2>/dev/null || true)
            if [[ "$proj" == "$project" ]] || [[ "$proj" =~ ^${project}-[0-9]+$ ]]; then
                cids+=("$cid")
            fi
        done
    fi

    local cid managed
    for cid in "${cids[@]}"; do
        [[ -z "$cid" ]] && continue
        managed=$(docker inspect -f '{{ index .Config.Labels "com.sailnexus.managed" }}' "$cid" 2>/dev/null)
        [[ "$managed" == "true" ]] && continue
        return 0  # found a non-managed container — project is non-empty
    done
    return 1
}

# Remove a project's (or shard family's) containers that are no longer
# running. They are corpses, not a stack: nothing restarts them, and
# leaving them in place both blocks the mutex (see _stack_has_containers)
# and makes the next `compose up` recreate them anyway. Managed
# llama-server siblings are left alone. Networks and volumes stay —
# compose reuses them and the wrappers' `down` wipes them explicitly.
_stack_reap_dead() {
    local project="$1"
    local all_cids=() cid proj managed reaped=0
    mapfile -t all_cids < <(docker ps -aq --filter status=exited --filter status=created --filter status=dead 2>/dev/null)
    for cid in "${all_cids[@]}"; do
        [[ -z "$cid" ]] && continue
        proj=$(docker inspect -f '{{ index .Config.Labels "com.docker.compose.project" }}' "$cid" 2>/dev/null || true)
        if [[ "$proj" == "$project" ]] || [[ "$proj" =~ ^${project}-[0-9]+$ ]]; then
            managed=$(docker inspect -f '{{ index .Config.Labels "com.sailnexus.managed" }}' "$cid" 2>/dev/null)
            [[ "$managed" == "true" ]] && continue
            docker rm "$cid" >/dev/null 2>&1 && reaped=$((reaped + 1))
        fi
    done
    if [[ "$reaped" -gt 0 ]]; then
        echo ">> stack-lock: reaped $reaped dead container(s) of \`$project\` (not running, nothing restarts them)" >&2
    fi
    return 0
}

# Map of project name → teardown command. Keep in sync with the `name:`
# fields in docker-compose.*.yml and the PROJECT consts in each wrapper.
_stack_teardown_cmd() {
    case "$1" in
        sailnexus)       echo "$(dirname "${BASH_SOURCE[0]}")/dev.sh down" ;;
        sailnexus-e2e)   echo "$(dirname "${BASH_SOURCE[0]}")/e2e-stack.sh down" ;;
        sailnexus-test)  echo "$(dirname "${BASH_SOURCE[0]}")/test-stack.sh down" ;;
        *) echo "" ;;
    esac
}

_all_stack_projects() {
    echo sailnexus sailnexus-e2e sailnexus-test
}

# Max time CI will wait for another stack family to go away before
# giving up. Only CI mode ever waits (dev refuses or tears down), so
# this is a CI budget. It used to be 4h, which is longer than every
# stack job's `timeout-minutes`: on 2026-09-29 the Integration job
# (30-minute timeout) sat in this loop behind a `sailnexus-e2e` stack
# until GitHub cancelled it, with nothing in the log saying who held
# the slot. 15 minutes leaves the Integration job half its budget to
# run the tests, and a timeout now exits with a line naming the
# holder. The mutex itself is unchanged: we still never proceed while
# another family is up. STACK_WAIT_MAX_SECONDS overrides (tests, or a
# job that genuinely wants to queue longer).
_stack_wait_max() {
    echo "${STACK_WAIT_MAX_SECONDS:-900}"
}

# One-line description of whoever holds <family>: the running compose
# projects in it (shards included) with container counts and the
# oldest container's start time, plus every lock file recorded for the
# family or any of its shards (owner, mode, start, wrapper pid).
# Diagnostic only — policy still reads _stack_lock_mode.
_stack_holder_summary() {
    local family="$1"
    local all_cids=() cid proj started
    local -A counts=() oldest=()
    mapfile -t all_cids < <(docker ps -q 2>/dev/null)
    for cid in "${all_cids[@]}"; do
        [[ -z "$cid" ]] && continue
        proj=$(docker inspect -f '{{ index .Config.Labels "com.docker.compose.project" }}' "$cid" 2>/dev/null || true)
        if [[ "$proj" == "$family" ]] || [[ "$proj" =~ ^${family}-[0-9]+$ ]]; then
            [[ "$(docker inspect -f '{{ index .Config.Labels "com.sailnexus.managed" }}' "$cid" 2>/dev/null)" == "true" ]] && continue
            counts[$proj]=$(( ${counts[$proj]:-0} + 1 ))
            started=$(docker inspect -f '{{ .State.StartedAt }}' "$cid" 2>/dev/null | cut -c1-19)
            if [[ -z "${oldest[$proj]:-}" ]] || [[ "$started" < "${oldest[$proj]}" ]]; then
                oldest[$proj]="$started"
            fi
        fi
    done
    local projects=""
    for proj in "${!counts[@]}"; do
        projects+="${projects:+, }${proj} (${counts[$proj]} running, up since ${oldest[$proj]}Z)"
    done

    local dir files=() f locks=""
    dir=$(_stack_lock_dir)
    shopt -s nullglob
    files=("$dir"/sailnexus-*-"$family".lock)
    if [[ "$family" == sailnexus-e2e || "$family" == sailnexus-test ]]; then
        files+=("$dir"/sailnexus-*-"$family"-[0-9]*.lock)
    fi
    shopt -u nullglob
    for f in "${files[@]}"; do
        locks+="${locks:+, }$(basename "$f" .lock): owner=$(stat -c '%U' "$f" 2>/dev/null || echo '?') mode=$(_stack_lock_field "$f" mode || true) started=$(_stack_lock_field "$f" started || true) pid=$(_stack_lock_field "$f" pid || true)"
    done
    echo "holder \`$family\`: containers=[${projects:-none}] locks=[${locks:-none}]"
}

# Internal: tear down <other> by calling its canonical `down` command.
# Logs the action so the user sees why their stack disappeared.
_stack_tear_down_other() {
    local other="$1"
    local cmd
    cmd=$(_stack_teardown_cmd "$other")
    [[ -n "$cmd" ]] || { echo ">> stack-lock: unknown project $other (skipped)" >&2; return 0; }
    echo ">> stack-lock: tearing down \`$other\` before bringing up our stack" >&2
    # shellcheck disable=SC2086
    $cmd
}

# Wait until <other>'s containers are gone. Containers are the
# ground-truth liveness signal; lock files contribute mode metadata
# for the heartbeat log only. NEVER tears down — the caller already
# decided to wait, doing teardown here defeats that decision and was
# the bug that let CI silently kill the operator's dev stack when
# the dev wrapper had exited and its lock file ownership was wrong.
#
# Polls every 30s, logs a heartbeat every minute. Times out after
# _stack_wait_max seconds (default 15 min). Cleans up its own stale lock
# files (best-effort, cross-user files are skipped silently).
_stack_wait_for_other() {
    local other="$1" self="$2"
    local max
    max=$(_stack_wait_max)
    local elapsed=0
    local interval=30
    local heartbeat_every=60
    local since_heartbeat=0
    while true; do
        _stack_reap_dead "$other"
        if ! _stack_has_containers "$other"; then
            # Done. Tidy any stale lock files we can.
            local lock_files=() f
            mapfile -t lock_files < <(_stack_lock_files "$other")
            for f in "${lock_files[@]}"; do rm -f "$f" 2>/dev/null || true; done
            return 0
        fi
        if [[ "$elapsed" -ge "$max" ]]; then
            local holder
            holder=$(_stack_holder_summary "$other")
            echo ">> stack-lock: timed out after ${max}s — \`$self\` gave up waiting; the slot is held by ${holder}. Set STACK_WAIT_MAX_SECONDS to queue longer." >&2
            if [[ -n "${GITHUB_ACTIONS:-}" ]]; then
                echo "::error title=stack-lock held::\`$self\` waited ${max}s for \`$other\` to go away; ${holder}"
            fi
            return 3
        fi
        if [[ "$elapsed" -eq 0 ]]; then
            echo ">> stack-lock: \`$self\` must wait; $(_stack_holder_summary "$other")" >&2
        fi
        if [[ "$since_heartbeat" -ge "$heartbeat_every" ]] || [[ "$elapsed" -eq 0 ]]; then
            local mode
            mode=$(_stack_lock_mode "$other")
            echo ">> stack-lock: \`$self\` waiting on \`$other\` (mode=${mode:-unknown}, ${elapsed}s elapsed, max ${max}s)" >&2
            since_heartbeat=0
        fi
        sleep "$interval"
        elapsed=$((elapsed + interval))
        since_heartbeat=$((since_heartbeat + interval))
    done
}

# Atomic stack-lock acquisition. Behaviour by (my-mode, other-mode):
#
#   ci  / dev    → WAIT for dev to finish (the developer keeps control)
#   ci  / ci     → WAIT (serial CI on the same runner)
#   dev / ci     → REFUSE (don't silently kill an in-flight CI run)
#   dev / dev    → tear down (shouldn't happen — single user)
#   any / <stale or container-only> → tear down + proceed
#
# An explicit STACK_FORCE_TEARDOWN=1 bypasses the dev/ci refusal — use
# only when you know what you're doing (e.g. cancelling a stuck CI run).
acquire_stack_lock() {
    local self="$1"
    local self_family
    self_family=$(_stack_family "$self")
    local mode
    mode=$(_stack_mode)
    local other
    for other in $(_all_stack_projects); do
        # Skip our own family — within-family parallelism (multiple e2e
        # shards) is the whole point; the lock file is per-shard.
        [[ "$other" == "$self_family" ]] && continue

        # Liveness ground truth = RUNNING containers, not lock files and
        # not exited leftovers.
        _stack_reap_dead "$other"
        local other_has_containers=0
        if _stack_has_containers "$other"; then other_has_containers=1; fi

        # Lock-file detection (cross-user via glob). Any file owned by
        # any user counts — sticky-bit /tmp means non-owners can't
        # remove a leaked file, so all callers must tolerate seeing
        # locks they didn't write.
        local lock_files=()
        mapfile -t lock_files < <(_stack_lock_files "$other")

        if [[ "$other_has_containers" == 0 ]]; then
            # No containers. Any lock files are stale. Try to reap our
            # own; ignore failures on cross-user files (harmless: the
            # next mutex pass treats them as absent too).
            local f
            for f in "${lock_files[@]}"; do rm -f "$f" 2>/dev/null || true; done
            continue
        fi

        # Containers exist. Determine the recorded mode (if any).
        local other_mode=""
        other_mode=$(_stack_lock_mode "$other")
        # Three cases:
        #   - Lock present, mode=dev  → operator brought this up
        #   - Lock present, mode=ci   → CI brought this up
        #   - No lock (or empty mode) → legacy / pre-mutex state
        # In the legacy case we treat the mode as UNKNOWN and apply
        # safe defaults: CI waits, dev tears down. Never silently
        # abort the operator's session.

        if [[ "$mode" == "ci" ]]; then
            # CI yields to anything else on the box.
            _stack_wait_for_other "$other" "$self" || return $?
            continue
        fi
        # mode=dev. If other is EXPLICITLY ci, REFUSE unless forced.
        if [[ "$other_mode" == "ci" ]] && [[ "${STACK_FORCE_TEARDOWN:-0}" != "1" ]]; then
            cat >&2 <<MSG
>> stack-lock: REFUSED — CI is currently running \`$other\`.

Bringing up \`$self\` now would silently abort an in-flight CI run.
Wait for CI to finish, OR cancel it explicitly:
  $(_stack_teardown_cmd "$other")
OR override (NOT recommended) with:
  STACK_FORCE_TEARDOWN=1 $0 ...

Lock holder:
$(stack_lock_describe "$other")
MSG
            return 4
        fi
        # mode=dev with other_mode in {dev, unknown, ci-but-forced}:
        # tear down. Unknown defaults to teardown because the operator
        # pressing F5 has the clearest intent and the legacy state is
        # never load-bearing.
        _stack_tear_down_other "$other" || return 2
    done
    # Write our own lock. Per-user file so cross-user write/rm is
    # never blocked by /tmp's sticky bit. Records the wrapper PID
    # (diagnostic only — see _stack_lock_alive for why containers are
    # the real liveness check), ISO timestamp, and mode.
    local self_lock
    self_lock=$(_stack_lock_file "$self")
    {
        echo "pid=$$"
        echo "started=$(date -u +%Y-%m-%dT%H:%M:%SZ)"
        echo "mode=$mode"
    } > "$self_lock"
    return 0
}

release_stack_lock() {
    local self="$1"
    local self_lock
    self_lock=$(_stack_lock_file "$self")
    rm -f "$self_lock" 2>/dev/null || true
}
