#!/usr/bin/env bash
set -Eeuo pipefail

set +x

: "${PORT:?Render must provide PORT}"
: "${AUTH_USER:?Set AUTH_USER to enable HTTP authentication}"
: "${AUTH_PASSWORD:?Set AUTH_PASSWORD to enable HTTP authentication}"
: "${VNC_PASSWORD:?Set VNC_PASSWORD to enable VNC authentication}"

if [[ "$AUTH_USER" == *:* || "$AUTH_USER" == *$'\n'* ]]; then
    echo "AUTH_USER must not contain a colon or newline." >&2
    exit 1
fi

if (( ${#AUTH_PASSWORD} < 16 )); then
    echo "AUTH_PASSWORD must contain at least 16 characters." >&2
    exit 1
fi

if (( ${#VNC_PASSWORD} != 8 )); then
    echo "VNC_PASSWORD must be exactly 8 characters for the configured VNC server." >&2
    exit 1
fi

if [[ ! "$PORT" =~ ^[0-9]+$ ]] || (( PORT < 1 || PORT > 65535 )); then
    echo "PORT must be a valid TCP port." >&2
    exit 1
fi

install -d -m 0700 /run/nginx /run/x11vnc
printf '%s\n' "$AUTH_PASSWORD" |
    htpasswd -B -i -c /run/nginx/.htpasswd "$AUTH_USER" >/dev/null
chmod 0600 /run/nginx/.htpasswd
x11vnc -storepasswd "$VNC_PASSWORD" /run/x11vnc/passwd >/dev/null 2>&1
chmod 0600 /run/x11vnc/passwd

envsubst '${PORT}' \
    < /etc/nginx/templates/default.conf.template \
    > /etc/nginx/conf.d/default.conf
nginx -t

export DISPLAY=:99
processes=()
Xvfb "$DISPLAY" -screen 0 1280x800x24 -nolisten tcp -noreset &
processes+=("$!")

cleanup() {
    if (( ${#processes[@]} > 0 )); then
        kill "${processes[@]}" 2>/dev/null || true
    fi
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

display_ready=false
for _ in {1..50}; do
    if xdpyinfo -display "$DISPLAY" >/dev/null 2>&1; then
        display_ready=true
        break
    fi
    sleep 0.2
done
if [[ "$display_ready" != true ]]; then
    echo "Xvfb did not become ready." >&2
    exit 1
fi

x11vnc \
    -display "$DISPLAY" \
    -localhost \
    -rfbport 5900 \
    -rfbauth /run/x11vnc/passwd \
    -forever \
    -shared &
processes+=("$!")

dotnet /app/QueueModelingGUI.dll &
processes+=("$!")

websockify 127.0.0.1:6080 127.0.0.1:5900 &
processes+=("$!")

nginx -g 'daemon off;' &
processes+=("$!")

set +e
wait -n "${processes[@]}"
status=$?
set -e
exit "$status"
