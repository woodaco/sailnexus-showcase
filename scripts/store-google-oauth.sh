#!/bin/bash
# Store Google OAuth credentials in SailNexus DB
# Usage: ./store-google-oauth.sh <client-id> <client-secret>

set -euo pipefail

CLIENT_ID="${1:?Usage: $0 <client-id> <client-secret>}"
CLIENT_SECRET="${2:?Usage: $0 <client-id> <client-secret>}"

echo "Storing Google OAuth credentials..."
echo "  Client ID: ${CLIENT_ID:0:20}..."
echo "  Client Secret: ${CLIENT_SECRET:0:20}..."

# Run dotnet command to store credentials
cd "$(dirname "$0")/.."
dotnet user-secrets set "GoogleOAuth:ClientId" "$CLIENT_ID"
dotnet user-secrets set "GoogleOAuth:ClientSecret" "$CLIENT_SECRET"

echo "Credentials stored. Restart the app to apply."
