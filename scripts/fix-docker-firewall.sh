#!/bin/bash
# Allow Docker sailnexus-network (172.20.0.0/16) to reach backend on host port 7107
# Self-elevates via pkexec (KDE graphical password prompt)

set -e

# Re-exec with pkexec if not root
if [ "$EUID" -ne 0 ]; then
    exec pkexec "$0" "$@"
fi

echo "Adding UFW rule: 172.20.0.0/16 -> host:7107..."
ufw allow from 172.20.0.0/16 to any port 7107 proto tcp
echo "UFW rule added (persistent across reboots)."

echo "Testing connectivity from python-scraper container..."
docker exec python-scraper curl -s --max-time 5 http://host.docker.internal:7107/api/health \
    && echo "SUCCESS: Backend reachable!" \
    || echo "FAIL: Still not reachable."