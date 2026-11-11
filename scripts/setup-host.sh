#!/usr/bin/env bash
#
# Idempotent host bootstrap for SailNexus development.
#
# Currently does one job: ensure /etc/docker/daemon.json contains explicit
# DNS servers so Docker BuildKit can reach apt mirrors during image builds.
# On hosts where /etc/resolv.conf points at systemd-resolved (127.0.0.53),
# the BuildKit build sandbox sits in a netns that cannot reach the host
# resolver, so `apt-get update` fails with "Temporary failure resolving
# 'deb.debian.org'". Setting daemon-level DNS makes both runtime
# containers and BuildKit builds resolve through 1.1.1.1 / 8.8.8.8.
#
# Run once after cloning. Re-runs are no-ops.
#
#   ./scripts/setup-host.sh
#
# Requires pkexec for the privileged write + dockerd restart.

set -euo pipefail

DAEMON_JSON=/etc/docker/daemon.json
DESIRED_DNS_PRIMARY="1.1.1.1"
DESIRED_DNS_SECONDARY="8.8.8.8"

if [[ ! -e "$DAEMON_JSON" ]]; then
    existing='{}'
else
    existing=$(cat "$DAEMON_JSON")
fi

# Merge in the desired DNS array, preserving every other top-level key.
# Pass the existing JSON via an env var (not stdin / not argv) so the
# Python script source can still come from a heredoc without a stdin
# collision.
merged=$(EXISTING_JSON="$existing" \
    PRIMARY="$DESIRED_DNS_PRIMARY" \
    SECONDARY="$DESIRED_DNS_SECONDARY" \
    python3 <<'PY'
import json, os
existing = os.environ["EXISTING_JSON"] or "{}"
primary = os.environ["PRIMARY"]
secondary = os.environ["SECONDARY"]
try:
    cfg = json.loads(existing)
    if not isinstance(cfg, dict):
        cfg = {}
except Exception:
    cfg = {}
dns = cfg.get("dns", [])
if not isinstance(dns, list):
    dns = []
if primary not in dns:
    dns.insert(0, primary)
if secondary not in dns:
    dns.append(secondary)
cfg["dns"] = dns
print(json.dumps(cfg, indent=4))
PY
)

# Compare merged vs existing to decide whether a write is needed. Compare
# *parsed* JSON so whitespace differences don't trigger spurious restarts.
needs_write=$(EXISTING_JSON="$existing" MERGED_JSON="$merged" python3 <<'PY'
import json, os
old = json.loads(os.environ["EXISTING_JSON"] or "{}")
new = json.loads(os.environ["MERGED_JSON"])
print("yes" if old != new else "no")
PY
)

if [[ "$needs_write" == "no" ]]; then
    echo ">> /etc/docker/daemon.json already has DNS configured — nothing to do."
    exit 0
fi

echo ">> writing $DAEMON_JSON with explicit DNS [$DESIRED_DNS_PRIMARY, $DESIRED_DNS_SECONDARY]"
tmpfile=$(mktemp -t daemon.json.XXXXXX)
trap 'rm -f "$tmpfile"' EXIT
printf '%s\n' "$merged" > "$tmpfile"

pkexec install -m 644 -o root -g root "$tmpfile" "$DAEMON_JSON"

echo ">> restarting dockerd to apply"
pkexec systemctl restart docker

echo -n ">> waiting for dockerd"
for _ in $(seq 1 30); do
    if docker info >/dev/null 2>&1; then
        echo " OK"
        echo ">> done. BuildKit can now resolve apt mirrors."
        exit 0
    fi
    echo -n "."
    sleep 1
done

echo
echo "ERROR: dockerd did not come back online within 30s. Check 'journalctl -u docker' " >&2
exit 1
