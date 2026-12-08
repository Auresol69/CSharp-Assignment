#!/usr/bin/env bash
set -euo pipefail

# ==============================================================================
# Zero-Token Cloudflare Quick Tunnel Deployment Script
# Uses cloudflare/cloudflared:latest Docker image + trycloudflare.com
# ==============================================================================
FRONTEND_PORT="${1:-5153}"

echo "=== Cloudflare Quick Tunnel Deployment ==="
echo "Frontend API Port: $FRONTEND_PORT"
echo "================================================================="

# Step 1: Pull cloudflared Docker image
echo "Step 1: Pulling cloudflared Docker image..."
docker pull cloudflare/cloudflared:latest > /dev/null 2>&1

# Step 2: Remove old tunnel container if exists
echo "Step 2: Removing old tunnel container..."
docker rm -f interacthub-tunnel 2>/dev/null || true

# Step 3: Start new tunnel container detached on host network
echo "Step 3: Starting cloudflared tunnel..."
docker run -d \
  --name interacthub-tunnel \
  --network host \
  cloudflare/cloudflared:latest \
  tunnel --no-autoupdate --url http://localhost:$FRONTEND_PORT

# Step 4: Wait for tunnel to establish
echo "Step 4: Waiting for tunnel to establish..."
sleep 5

# Step 5: Parse the generated URL from docker logs with retry
echo "Step 5: Parsing tunnel URL from logs (with retry)..."
TUNNEL_URL=""
for i in $(seq 1 30); do
  TUNNEL_URL=$(docker logs interacthub-tunnel 2>&1 | grep -oE 'https?://[a-z0-9-]+\.trycloudflare\.com' | tail -1)
  if [ -n "$TUNNEL_URL" ]; then
    echo "✅ Tunnel URL detected: $TUNNEL_URL"
    break
  fi
  # Debug: show last few log lines on attempt 10, 20
  if [ $i -eq 10 ] || [ $i -eq 20 ]; then
    echo "--- Debug logs (attempt $i) ---"
    docker logs interacthub-tunnel 2>&1 | tail -5
    echo "--- End debug ---"
  fi
  echo "Attempt ${i}/30: URL not yet visible in logs. Waiting 2s..."
  sleep 2
done

if [ -z "$TUNNEL_URL" ]; then
  echo "❌ Failed to detect Cloudflare Tunnel URL after 60s"
  docker logs interacthub-tunnel
  exit 1
fi

# Step 6: Export URL for GitHub Actions workflow
echo "Step 6: Exporting URL for GitHub Actions..."
echo "public_url=$TUNNEL_URL" >> $GITHUB_OUTPUT

# Step 7: Final summary
echo "================================================================="
echo "Cloudflare Quick Tunnel is LIVE!"
echo "Public URL: $TUNNEL_URL"
echo "================================================================="
