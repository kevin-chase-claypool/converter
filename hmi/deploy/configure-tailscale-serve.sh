#!/usr/bin/env bash
set -Eeuo pipefail

hmi_service=xytheta-hmi-web.service
settings_service=xytheta-settings.service
sender_service=converter-v2-sender.service
hmi_port=8766
sender_port=8767
hmi_https=443
sender_https=8443
backup_root=/var/backups/converter-v2/tailscale/serve

if [[ $EUID -ne 0 ]]; then
    echo "This helper must run as root." >&2
    exit 1
fi

for command_name in curl python3 ss systemctl tailscale; do
    if ! command -v "$command_name" >/dev/null 2>&1; then
        echo "$command_name is required for Tailscale Serve configuration." >&2
        exit 1
    fi
done

systemctl is-active --quiet ssh NetworkManager tailscaled \
    "$hmi_service" "$settings_service" "$sender_service"

for port in "$hmi_port" "$sender_port"; do
    if ! ss -ltn "sport = :$port" | grep -q "127.0.0.1:$port"; then
        echo "Required loopback listener 127.0.0.1:$port is unavailable." >&2
        exit 1
    fi
done

curl --silent --show-error --fail --max-time 5 \
    "http://127.0.0.1:$hmi_port/" >/dev/null
curl --silent --show-error --fail --max-time 5 \
    "http://127.0.0.1:$sender_port/healthz" >/dev/null

timestamp=$(date -u +%Y%m%dT%H%M%SZ)
backup_dir=$backup_root/$timestamp
install -d -m 0700 "$backup_root" "$backup_dir"

tailscale status --json >"$backup_dir/tailscale-status.json"
tailscale debug prefs >"$backup_dir/tailscale-prefs.json"
tailscale serve status --json >"$backup_dir/serve-status.json"
tailscale funnel status >"$backup_dir/funnel-status.txt"
chmod 0600 "$backup_dir"/*

previous_shields_up=$(
    python3 -c \
        'import json,sys; print(str(json.load(sys.stdin)["ShieldsUp"]).lower())' \
        <"$backup_dir/tailscale-prefs.json"
)

current_route_state=$(
    python3 - \
        "$backup_dir/serve-status.json" \
        "$backup_dir/tailscale-status.json" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as source:
    config = json.load(source)
with open(sys.argv[2], encoding="utf-8") as source:
    status = json.load(source)

if not config:
    print("empty")
    raise SystemExit(0)

dns_name = status["Self"]["DNSName"].rstrip(".")
tcp = config.get("TCP", {})
web = config.get("Web", {})
expected_tcp = {"443", "8443"}
expected_web = {
    f"{dns_name}:443": {
        "Handlers": {
            "/": {"Proxy": "http://127.0.0.1:8766"},
        },
    },
    f"{dns_name}:8443": {
        "Handlers": {
            "/": {"Proxy": "http://127.0.0.1:8767"},
        },
    },
}
if (
    set(tcp) != expected_tcp
    or web != expected_web
    or "AllowFunnel" in json.dumps(config)
):
    print("unexpected")
else:
    print("expected")
PY
)

if [[ "$current_route_state" == "unexpected" ]]; then
    echo "Existing Serve configuration contains routes not owned by this project." >&2
    echo "Review $backup_dir/serve-status.json before applying this helper." >&2
    exit 1
fi

route_was_configured=0
if [[ "$current_route_state" == "expected" ]]; then
    route_was_configured=1
fi

rollback() {
    set +e
    echo "Tailscale Serve verification failed; restoring previous preferences." >&2
    if [[ "$route_was_configured" -eq 0 ]]; then
        tailscale serve reset >/dev/null 2>&1 || true
    else
        tailscale serve --bg --https="$hmi_https" --yes \
            "http://127.0.0.1:$hmi_port" >/dev/null 2>&1 || true
        tailscale serve --bg --https="$sender_https" --yes \
            "http://127.0.0.1:$sender_port" >/dev/null 2>&1 || true
    fi
    tailscale set --shields-up="$previous_shields_up" >/dev/null 2>&1 || true
    systemctl is-active --quiet ssh NetworkManager tailscaled || true
    set -e
}

rolling_back=0
on_error() {
    local code=$?
    if [[ "$rolling_back" -eq 0 ]]; then
        rolling_back=1
        rollback
    fi
    exit "$code"
}
trap on_error ERR

tailscale set --shields-up=false
tailscale serve --bg --https="$hmi_https" --yes \
    "http://127.0.0.1:$hmi_port" >/dev/null
tailscale serve --bg --https="$sender_https" --yes \
    "http://127.0.0.1:$sender_port" >/dev/null

status_json=$(tailscale status --json)
dns_name=$(
    python3 -c \
        'import json,sys; print(json.load(sys.stdin)["Self"]["DNSName"].rstrip("."))' \
        <<<"$status_json"
)
tailscale_ip=$(
    python3 -c \
        'import json,sys; d=json.load(sys.stdin); print(next(ip for ip in d["Self"]["TailscaleIPs"] if ":" not in ip))' \
        <<<"$status_json"
)
backend_state=$(
    python3 -c \
        'import json,sys; print(json.load(sys.stdin)["BackendState"])' \
        <<<"$status_json"
)

if [[ "$backend_state" != "Running" ]]; then
    echo "Tailscale backend is $backend_state instead of Running." >&2
    false
fi

curl --silent --show-error --fail --max-time 15 \
    --resolve "$dns_name:$hmi_https:$tailscale_ip" \
    "https://$dns_name/" >/dev/null
curl --silent --show-error --fail --max-time 15 \
    --resolve "$dns_name:$sender_https:$tailscale_ip" \
    "https://$dns_name:$sender_https/healthz" >/dev/null
curl --silent --show-error --fail --max-time 10 \
    --resolve "$dns_name:$hmi_https:$tailscale_ip" \
    "https://$dns_name/api/settings/status" >/dev/null

tailscale serve status --json >"$backup_dir/applied-serve-status.json"
tailscale funnel status >"$backup_dir/applied-funnel-status.txt"
chmod 0600 \
    "$backup_dir/applied-serve-status.json" \
    "$backup_dir/applied-funnel-status.txt"

python3 - "$backup_dir/applied-serve-status.json" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as source:
    config = json.load(source)

text = json.dumps(config)
if "AllowFunnel" in text:
    raise SystemExit("Tailscale Funnel must remain disabled.")
if config.get("TCP", {}).get("443", {}).get("HTTPS") is not True:
    raise SystemExit("Tailscale Serve HTTPS port 443 is not active.")
if config.get("TCP", {}).get("8443", {}).get("HTTPS") is not True:
    raise SystemExit("Tailscale Serve HTTPS port 8443 is not active.")
PY

if grep -q "Funnel on" "$backup_dir/applied-funnel-status.txt"; then
    echo "Tailscale Funnel unexpectedly became active." >&2
    false
fi

tailscale debug prefs | tee "$backup_dir/applied-prefs.json" >/dev/null
chmod 0600 "$backup_dir/applied-prefs.json"
python3 - "$backup_dir/applied-prefs.json" <<'PY'
import json
import sys

with open(sys.argv[1], encoding="utf-8") as source:
    prefs = json.load(source)

if prefs.get("ShieldsUp") is not False:
    raise SystemExit("Shields Up must be disabled for Serve TCP routing.")
if prefs.get("RunSSH") is not False:
    raise SystemExit("Tailscale SSH must remain disabled.")
if prefs.get("AdvertiseRoutes"):
    raise SystemExit("This helper must not advertise subnet routes.")
PY

systemctl is-active --quiet ssh NetworkManager tailscaled \
    "$hmi_service" "$settings_service" "$sender_service"

trap - ERR

cat <<EOF
TAILSCALE_DNS_NAME=$dns_name
TOUCH_HMI_URL=https://$dns_name/
BROWSER_HMI_URL=https://$dns_name/desktop/
SENDER_URL=https://$dns_name:$sender_https
BACKUP_DIR=$backup_dir
EOF
