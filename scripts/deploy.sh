#!/usr/bin/env bash
set -euo pipefail

# ==============================================================================
# Cloudflare Tunnel Deployment Script (Zero-Token or Named Tunnel)
# Uses cloudflare/cloudflared:latest Docker image
# ==============================================================================
FRONTEND_PORT="${1:-80}"
TUNNEL_CONTAINER="interacthub-tunnel"
# Lấy token từ môi trường nếu có (bí danh secrets.CLOUDFLARE_TUNNEL_TOKEN)
TUNNEL_TOKEN="${CLOUDFLARE_TUNNEL_TOKEN:-}"

echo "=== Cloudflare Tunnel Deployment ==="
echo "Target Port: $FRONTEND_PORT"
if [ -n "$TUNNEL_TOKEN" ]; then
  echo "Mode: Named Tunnel (using token)"
else
  echo "Mode: Quick Tunnel (trycloudflare.com)"
fi
echo "================================================================="

# Step 1: Pull cloudflared Docker image
echo "Step 1: Pulling cloudflared Docker image..."
docker pull cloudflare/cloudflared:latest > /dev/null 2>&1

# Step 2: Remove old tunnel container if exists
echo "Step 2: Removing old tunnel container..."
docker rm -f "$TUNNEL_CONTAINER" 2>/dev/null || true

# Step 3: Start tunnel container
echo "Step 3: Starting cloudflared tunnel..."
if [ -n "$TUNNEL_TOKEN" ]; then
  # Named Tunnel
  docker run -d \
    --name "$TUNNEL_CONTAINER" \
    --network host \
    cloudflare/cloudflared:latest \
    tunnel --no-autoupdate run --token "$TUNNEL_TOKEN"
else
  # Quick Tunnel (Zero-token)
  docker run -d \
    --name "$TUNNEL_CONTAINER" \
    --network host \
    cloudflare/cloudflared:latest \
    tunnel --no-autoupdate --url "http://localhost:$FRONTEND_PORT"
fi

# Step 4: Wait for tunnel and parse URL (only if Quick Tunnel)
if [ -z "$TUNNEL_TOKEN" ]; then
  echo "Step 4: Waiting for Quick Tunnel to generate URL..."
  TUNNEL_URL=""
  MAX_RETRIES=20
  RETRY_INTERVAL=5

  for i in $(seq 1 $MAX_RETRIES); do
    # cloudflared logs to stderr, so 2>&1 is critical
    TUNNEL_URL=$(docker logs "$TUNNEL_CONTAINER" 2>&1 | grep -oE 'https://[a-z0-9-]+\.trycloudflare\.com' | head -n 1 || true)
    
    if [ -n "$TUNNEL_URL" ]; then
      echo "✅ Tunnel URL detected: $TUNNEL_URL"
      break
    fi
    
    echo "Attempt ${i}/${MAX_RETRIES}: URL not yet visible. Waiting ${RETRY_INTERVAL}s..."
    sleep "$RETRY_INTERVAL"
  done

  if [ -z "$TUNNEL_URL" ]; then
    echo "❌ ERROR: Failed to detect Cloudflare Tunnel URL after $((MAX_RETRIES * RETRY_INTERVAL))s"
    echo "--- FULL CONTAINER LOGS ---"
    docker logs "$TUNNEL_CONTAINER" 2>&1
    echo "--- END LOGS ---"
    exit 1
  fi

  # Export URL for GitHub Actions (safe for local runs)
  if [ -n "${GITHUB_OUTPUT:-}" ]; then
    echo "public_url=$TUNNEL_URL" >> "$GITHUB_OUTPUT"
  fi
else
  echo "Step 4: Named Tunnel started. (URL is managed in Cloudflare Dashboard)"
  # If using named tunnel, public_url should ideally be passed via vars.PUBLIC_URL in workflow
  # but we set a placeholder to avoid breaking steps that depend on this output.
  if [ -n "${GITHUB_OUTPUT:-}" ]; then
    echo "public_url=CLOUDFLARE_NAMED_TUNNEL" >> "$GITHUB_OUTPUT"
  fi
fi

echo "================================================================="
echo "Deployment logic complete."
echo "================================================================="
