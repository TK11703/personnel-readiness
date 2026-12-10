#!/bin/sh
# Writes the browser's runtime configuration and the matching security headers from environment variables.
set -eu

# Escapes backslashes and double quotes so values stay valid JSON strings.
esc() { printf '%s' "$1" | sed 's/\\/\\\\/g; s/"/\\"/g'; }

# Microsoft Entra sign-in host: https://login.microsoftonline.com (default) or a sovereign cloud such as
# https://login.microsoftonline.us. Only a bare https origin is accepted because it goes into the CSP.
authority="${AUTHORITY_HOST:-https://login.microsoftonline.com}"
authority="${authority%/}"
if ! printf '%s' "$authority" | grep -Eq '^https://[A-Za-z0-9.-]+$'; then
  echo "40-write-config.sh: AUTHORITY_HOST must be an https origin, got: $authority" >&2
  exit 1
fi

mkdir -p /tmp/runtime
cat > /tmp/runtime/config.json <<EOF
{
  "apiBaseUrl": "$(esc "${API_BASE_URL:-}")",
  "authorityHost": "$(esc "$authority")",
  "tenantId": "$(esc "${TENANT_ID:-}")",
  "clientId": "$(esc "${CLIENT_ID:-}")",
  "apiScope": "$(esc "${API_SCOPE:-}")"
}
EOF
sed "s|__AUTHORITY_HOST__|$authority|g" /etc/nginx/security-headers.conf.src > /tmp/runtime/security-headers.conf
echo "40-write-config.sh: wrote /tmp/runtime/config.json and security-headers.conf"
