#!/bin/bash
# SailboatNexus Server Setup Script
# Initial setup for Ubuntu/Debian server before deploying SailboatNexus
#
# This script will:
# 1. Update system packages
# 2. Install Docker and Docker Compose
# 3. Configure firewall (UFW)
# 4. Install fail2ban for SSH protection
# 5. Create application directory
# 6. Set up automatic security updates
#
# Usage: sudo ./setup-server.sh
set -e

# Colors
RED='\033[0;31m'
GREEN='\033[0;32m'
YELLOW='\033[1;33m'
BLUE='\033[0;34m'
NC='\033[0m'

# Check if running as root
if [[ $EUID -ne 0 ]]; then
   echo -e "${RED}This script must be run as root (use sudo)${NC}"
   exit 1
fi

echo -e "${BLUE}"
echo "=============================================="
echo "    SailboatNexus Server Setup"
echo "=============================================="
echo -e "${NC}"

# Get the actual user (not root)
ACTUAL_USER=${SUDO_USER:-$USER}
APP_DIR="/opt/sailnexus"

echo -e "${YELLOW}Setting up server for user: $ACTUAL_USER${NC}"
echo ""

# 1. Update System
echo -e "${BLUE}[1/7] Updating system packages...${NC}"
apt-get update
apt-get upgrade -y
apt-get install -y \
    curl \
    wget \
    git \
    htop \
    net-tools \
    ca-certificates \
    gnupg \
    lsb-release \
    ufw \
    fail2ban \
    unattended-upgrades \
    apt-listchanges

echo -e "${GREEN}System packages updated.${NC}"

# 2. Install Docker
echo -e "${BLUE}[2/7] Installing Docker...${NC}"

# Remove old versions
apt-get remove -y docker docker-engine docker.io containerd runc 2>/dev/null || true

# Add Docker's official GPG key
install -m 0755 -d /etc/apt/keyrings
curl -fsSL https://download.docker.com/linux/ubuntu/gpg | gpg --dearmor -o /etc/apt/keyrings/docker.gpg
chmod a+r /etc/apt/keyrings/docker.gpg

# Set up the repository
echo \
  "deb [arch=$(dpkg --print-architecture) signed-by=/etc/apt/keyrings/docker.gpg] https://download.docker.com/linux/ubuntu \
  $(. /etc/os-release && echo "$VERSION_CODENAME") stable" | \
  tee /etc/apt/sources.list.d/docker.list > /dev/null

# Install Docker
apt-get update
apt-get install -y docker-ce docker-ce-cli containerd.io docker-buildx-plugin docker-compose-plugin

# Add user to docker group
usermod -aG docker "$ACTUAL_USER"

# Enable Docker service
systemctl enable docker
systemctl start docker

echo -e "${GREEN}Docker installed.${NC}"

# 3. Configure Firewall (UFW)
echo -e "${BLUE}[3/7] Configuring firewall...${NC}"

# Reset UFW to defaults
ufw --force reset

# Default policies - deny all incoming, allow all outgoing
ufw default deny incoming
ufw default allow outgoing

# Allow SSH (important! don't lock yourself out)
ufw allow ssh

# NOTE: We do NOT open any other ports!
# All external traffic comes through Cloudflare Tunnel
# which runs inside Docker and connects outbound

# Enable UFW
ufw --force enable

echo -e "${GREEN}Firewall configured - only SSH (22) is open.${NC}"
echo -e "${YELLOW}All web traffic will go through Cloudflare Tunnel (no ports needed).${NC}"

# 4. Configure Fail2ban
echo -e "${BLUE}[4/7] Configuring fail2ban...${NC}"

cat > /etc/fail2ban/jail.local << 'EOF'
[DEFAULT]
bantime = 1h
findtime = 10m
maxretry = 5
ignoreip = 127.0.0.1/8 ::1

[sshd]
enabled = true
port = ssh
filter = sshd
logpath = /var/log/auth.log
maxretry = 3
bantime = 24h
EOF

systemctl enable fail2ban
systemctl restart fail2ban

echo -e "${GREEN}Fail2ban configured - SSH brute force protection enabled.${NC}"

# 5. Create Application Directory
echo -e "${BLUE}[5/7] Creating application directory...${NC}"

mkdir -p "$APP_DIR"
mkdir -p "$APP_DIR/backups"
mkdir -p "$APP_DIR/logs"
chown -R "$ACTUAL_USER:$ACTUAL_USER" "$APP_DIR"

echo -e "${GREEN}Application directory created at $APP_DIR${NC}"

# 6. Configure Automatic Security Updates
echo -e "${BLUE}[6/7] Configuring automatic security updates...${NC}"

cat > /etc/apt/apt.conf.d/20auto-upgrades << 'EOF'
APT::Periodic::Update-Package-Lists "1";
APT::Periodic::Unattended-Upgrade "1";
APT::Periodic::AutocleanInterval "7";
EOF

cat > /etc/apt/apt.conf.d/50unattended-upgrades << 'EOF'
Unattended-Upgrade::Allowed-Origins {
    "${distro_id}:${distro_codename}";
    "${distro_id}:${distro_codename}-security";
    "${distro_id}ESMApps:${distro_codename}-apps-security";
    "${distro_id}ESM:${distro_codename}-infra-security";
};
Unattended-Upgrade::AutoFixInterruptedDpkg "true";
Unattended-Upgrade::MinimalSteps "true";
Unattended-Upgrade::Remove-Unused-Kernel-Packages "true";
Unattended-Upgrade::Remove-Unused-Dependencies "true";
EOF

echo -e "${GREEN}Automatic security updates configured.${NC}"

# 7. Set System Limits for Docker
echo -e "${BLUE}[7/7] Optimizing system for Docker...${NC}"

# Increase file limits
cat >> /etc/security/limits.conf << 'EOF'
* soft nofile 65536
* hard nofile 65536
* soft nproc 65536
* hard nproc 65536
EOF

# Optimize sysctl for containers
cat > /etc/sysctl.d/99-sailboatnexus.conf << 'EOF'
# Increase max connections
net.core.somaxconn = 65535
net.ipv4.tcp_max_syn_backlog = 65535

# Enable TCP BBR congestion control
net.core.default_qdisc = fq
net.ipv4.tcp_congestion_control = bbr

# Increase memory for network
net.core.rmem_max = 16777216
net.core.wmem_max = 16777216

# VM settings for better container performance
vm.swappiness = 10
vm.dirty_ratio = 60
vm.dirty_background_ratio = 2
EOF

sysctl -p /etc/sysctl.d/99-sailboatnexus.conf

echo -e "${GREEN}System optimized for Docker.${NC}"

# Done!
echo ""
echo -e "${GREEN}=============================================="
echo "    Server Setup Complete!"
echo "==============================================${NC}"
echo ""
echo -e "Application directory: ${BLUE}$APP_DIR${NC}"
echo ""
echo -e "${YELLOW}SECURITY STATUS:${NC}"
echo "  - Firewall: ENABLED (only SSH open)"
echo "  - Fail2ban: ENABLED (SSH brute force protection)"
echo "  - Auto-updates: ENABLED (security patches)"
echo ""
echo -e "${YELLOW}NEXT STEPS:${NC}"
echo "1. Log out and back in (for docker group to take effect)"
echo "2. Clone the repository:"
echo "   cd $APP_DIR"
echo "   git clone https://github.com/YOUR_USERNAME/SailboatNexus.git ."
echo ""
echo "3. Generate secrets:"
echo "   ./scripts/local-deploy/generate-secrets.sh"
echo ""
echo "4. Configure Cloudflare Tunnel (see docs/LOCAL_DEPLOYMENT.md)"
echo ""
echo "5. Deploy:"
echo "   docker compose --env-file config/local-deploy.env --env-file .env -f docker-compose.local.yml up -d"
echo ""
echo -e "${RED}IMPORTANT: Reboot recommended to apply all changes.${NC}"
echo "Run: sudo reboot"
