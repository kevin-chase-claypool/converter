#!/usr/bin/env bash
set -Eeuo pipefail

export_token_file=${1:-}
env_file=/etc/converter-v2/sender.env
sender_service=converter-v2-sender.service
hmi_service=xytheta-hmi-web.service
backup_root=/var/backups/converter-v2/sender/token-rotations
timestamp=$(date -u +%Y%m%d%H%M%S)
backup_dir=$backup_root/$timestamp

if [[ $EUID -ne 0 ]]; then
    echo "This token rotation must run as root." >&2
    exit 1
fi
if [[ ! -f "$env_file" ]]; then
    echo "Sender environment file is missing: $env_file" >&2
    exit 1
fi
if [[ -n "$export_token_file" && "$export_token_file" != /tmp/* ]]; then
    echo "Token export path must be under /tmp." >&2
    exit 1
fi

for command_name in awk curl openssl python3 runuser systemctl sha256sum; do
    if ! command -v "$command_name" >/dev/null 2>&1; then
        echo "$command_name is required for token rotation." >&2
        exit 1
    fi
done

current_token=$(
    awk -F= '
        $1 == "CONVERTER_V2_SENDER_TOKEN" {
            sub(/^[^=]*=/, "")
            print
            exit
        }
    ' "$env_file"
)
if [[ ${#current_token} -lt 32 ]]; then
    echo "Current sender token is missing or invalid." >&2
    exit 1
fi

api_request() {
    local token=$1
    shift
    printf 'header = "Authorization: Bearer %s"\n' "$token" |
        curl --config - --silent --show-error --fail --max-time 2 "$@"
}

current_status=$(api_request "$current_token" http://127.0.0.1:8767/api/v1/status)
python3 -c '
import json
import sys

status = json.loads(sys.argv[1])
if status.get("controllerState") != "Idle":
    raise SystemExit("Sender controller is not Idle.")
if status.get("activeJobId"):
    raise SystemExit("An active sender job is present.")
' "$current_status"

install -d -m 0700 "$backup_root"
install -d -m 0700 "$backup_dir"
install -m 0600 -o root -g root "$env_file" "$backup_dir/sender.env"
echo "Backed up sender environment to $backup_dir/sender.env"

new_token=$(openssl rand -hex 32)
if [[ ${#new_token} -ne 64 ]]; then
    echo "Token generation failed." >&2
    exit 1
fi

write_new_environment() {
    local token=$1
    local target=$2
    ROTATED_SENDER_TOKEN="$token" awk '
        BEGIN {
            token = ENVIRON["ROTATED_SENDER_TOKEN"]
            written = 0
        }
        /^CONVERTER_V2_SENDER_TOKEN=/ {
            print "CONVERTER_V2_SENDER_TOKEN=" token
            written = 1
            next
        }
        { print }
        END {
            if (!written) {
                print "CONVERTER_V2_SENDER_TOKEN=" token
            }
        }
    ' "$env_file" >"$target"
    chown root:root "$target"
    chmod 0600 "$target"
}

staged_env="/etc/converter-v2/.sender.env.rotate.$timestamp"
restore_environment() {
    local temporary="/etc/converter-v2/.sender.env.restore.$timestamp"
    install -m 0600 -o root -g root "$backup_dir/sender.env" "$temporary"
    mv -f "$temporary" "$env_file"
}

wait_sender() {
    local token=$1
    local deadline=$((SECONDS + 30))
    while (( SECONDS < deadline )); do
        local health
        health=$(curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8767/healthz || true)
        if { [[ "$health" == *'"serviceMode":"mock"'* ]] ||
             [[ "$health" == *'"serviceMode":"grblhal-telnet"'* ]]; } &&
           { [[ "$health" == *'"hasHardwareAuthority":false'* ]] ||
             [[ "$health" == *'"hasHardwareAuthority":true'* ]]; } &&
           api_request "$token" http://127.0.0.1:8767/api/v1/status >/dev/null; then
            return 0
        fi
        sleep 1
    done
    return 1
}

wait_hmi() {
    local deadline=$((SECONDS + 30))
    while (( SECONDS < deadline )); do
        curl --silent --show-error --no-buffer --max-time 2 \
            http://127.0.0.1:8766/api/sender/events \
            >/tmp/sender-token-rotation-events.txt 2>/dev/null || true
        if curl --silent --show-error --fail --max-time 2 \
                http://127.0.0.1:8766/ >/dev/null &&
           grep -q "event: sender-state" \
                /tmp/sender-token-rotation-events.txt &&
           runuser -u rpi -- env \
                XDG_RUNTIME_DIR=/run/user/1000 \
                DBUS_SESSION_BUS_ADDRESS=unix:path=/run/user/1000/bus \
                systemctl --user is-active --quiet xytheta-hmi-kiosk.service; then
            rm -f /tmp/sender-token-rotation-events.txt
            return 0
        fi
        sleep 1
    done
    rm -f /tmp/sender-token-rotation-events.txt
    return 1
}

rollback_and_fail() {
    local message=$1
    echo "$message" >&2
    echo "Rolling back sender token and restarting services." >&2
    set +e
    restore_environment
    systemctl restart "$sender_service"
    wait_sender "$current_token"
    systemctl restart "$hmi_service"
    wait_hmi
    journalctl -u "$sender_service" -u "$hmi_service" -n 60 --no-pager >&2
    set -e
    exit 1
}

trap 'rm -f -- "$staged_env"' EXIT
write_new_environment "$new_token" "$staged_env"
mv -f "$staged_env" "$env_file"
trap - EXIT

if ! systemctl restart "$sender_service" ||
   ! wait_sender "$new_token"; then
    rollback_and_fail "Sender did not accept the rotated token."
fi
if ! systemctl restart "$hmi_service" ||
   ! wait_hmi; then
    rollback_and_fail "HMI proxy did not accept the rotated token."
fi
if ! systemctl is-active --quiet ssh NetworkManager tailscaled "$sender_service" "$hmi_service"; then
    rollback_and_fail "A required host service stopped during token rotation."
fi

if [[ -n "$export_token_file" ]]; then
    install -m 0600 -o root -g root /dev/null "$export_token_file"
    printf '%s' "$new_token" >"$export_token_file"
fi

mapfile -t backups < <(
    find "$backup_root" -mindepth 1 -maxdepth 1 -type d -printf '%T@ %p\n' |
        sort -nr |
        cut -d' ' -f2-
)
for candidate in "${backups[@]:5}"; do
    [[ -n "$candidate" ]] || continue
    rm -rf -- "$candidate"
done

unset current_token new_token current_status
echo "Sender token rotated at $timestamp."
echo "Sender environment backup: $backup_dir/sender.env"
echo "Host services and HMI sender SSE verified with the new token."
