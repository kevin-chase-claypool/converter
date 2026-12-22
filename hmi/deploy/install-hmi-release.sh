#!/usr/bin/env bash
set -Eeuo pipefail

archive=${1:?archive path is required}
release_id=${2:?release id is required}
expected_sha256=${3:?archive sha256 is required}

current_link=/home/rpi/xytheta-hmi
release_root=/home/rpi/xytheta-hmi-releases
release_dir=$release_root/$release_id
staging_dir=$release_root/.staging-$release_id
backup_root=/var/backups/converter-v2/hmi
backup_dir=$backup_root/$release_id
web_unit=/etc/systemd/system/xytheta-hmi-web.service
settings_unit=/etc/systemd/system/xytheta-settings.service
camera_unit=/etc/systemd/system/xytheta-camera.service
display_power_unit=/etc/systemd/system/xytheta-display-power.service
battery_guard_unit=/etc/systemd/system/xytheta-battery-guard.service
battery_modules_file=/etc/modules-load.d/xytheta-battery.conf
camera_env=/etc/converter-v2/camera.env
kiosk_unit=/home/rpi/.config/systemd/user/xytheta-hmi-kiosk.service
autostart_file=/home/rpi/.config/labwc/autostart
web_service=xytheta-hmi-web.service
settings_service=xytheta-settings.service
camera_service=xytheta-camera.service
display_power_service=xytheta-display-power.service
battery_guard_service=xytheta-battery-guard.service
kiosk_service=xytheta-hmi-kiosk.service
run_user=rpi
run_uid=1000

if [[ $EUID -ne 0 ]]; then
    echo "This installer must run as root." >&2
    exit 1
fi

case "$release_id" in
    *[!A-Za-z0-9._-]*|"")
        echo "Invalid release id." >&2
        exit 1
        ;;
esac

actual_sha256=$(sha256sum "$archive" | awk '{print $1}')
if [[ "$actual_sha256" != "$expected_sha256" ]]; then
    echo "HMI archive checksum mismatch." >&2
    exit 1
fi

for command_name in curl nmcli python3 sha256sum tar systemctl runuser wlopm wlrctl; do
    if ! command -v "$command_name" >/dev/null 2>&1; then
        echo "$command_name is required for HMI OTA verification." >&2
        exit 1
    fi
done

if ! id "$run_user" >/dev/null 2>&1; then
    echo "Required HMI user $run_user does not exist." >&2
    exit 1
fi
if [[ ! -e "$current_link" ]]; then
    echo "Current HMI path does not exist: $current_link" >&2
    exit 1
fi
if [[ -e "$release_dir" ]]; then
    echo "HMI release already exists: $release_dir" >&2
    exit 1
fi

install -d -m 0755 "$release_root" "$backup_root"
install -d -m 0700 "$backup_dir"
rm -rf -- "$staging_dir"
install -d -m 0755 "$staging_dir"
trap 'rm -rf -- "$staging_dir"' EXIT
tar -xzf "$archive" -C "$staging_dir"
if [[ ! -f "$staging_dir/SHA256SUMS" ]]; then
    echo "HMI bundle is missing SHA256SUMS." >&2
    exit 1
fi
(
    cd "$staging_dir"
    sha256sum --check SHA256SUMS
)

for required in \
    app.js \
    live-preview.js \
    plasma-renderer.js \
    eta-estimator.js \
    operator-controls.js \
    viewport-fit.js \
    index.html \
    styles.css \
    theta-turnstone-theme.css \
    sender-client.js \
    server.py \
    desktop/index.html \
    desktop/desktop.css \
    desktop/desktop.js \
    desktop/theta-turnstone-desktop.css \
    xytheta-settings-service.py \
    xytheta-camera-service.py \
    xytheta-display-power.py \
    xytheta-battery-guard.py \
    assets/cmy-ring-v12.png \
    assets/Cinzel-VariableFont_wght.ttf \
    assets/TurnstoneCinzel-Regular.ttf \
    assets/OFL-Cinzel.txt \
    assets/TURNSTONE-FONT-NOTICE.txt \
    assets/turnstone-frame.svg \
    deploy/xytheta-hmi-web.service \
    deploy/xytheta-settings.service \
    deploy/xytheta-camera.service \
    deploy/xytheta-display-power.service \
    deploy/xytheta-battery-guard.service \
    deploy/xytheta-battery.modules-load.conf \
    deploy/camera.env \
    deploy/xytheta-hmi-kiosk.service \
    deploy/labwc-autostart \
    BUILD_ID; do
    if [[ ! -f "$staging_dir/$required" ]]; then
        echo "HMI bundle is missing $required." >&2
        exit 1
    fi
done

chown -R root:root "$staging_dir"
find "$staging_dir" -type d -exec chmod 0755 {} +
find "$staging_dir" -type f -exec chmod 0644 {} +
chmod 0755 "$staging_dir/xytheta-settings-service.py" \
    "$staging_dir/xytheta-camera-service.py" \
    "$staging_dir/xytheta-display-power.py" \
    "$staging_dir/xytheta-battery-guard.py" \
    "$staging_dir/deploy/labwc-autostart"
mv "$staging_dir" "$release_dir"
trap - EXIT

copy_if_present() {
    local source=$1
    local destination=$2
    if [[ -f "$source" ]]; then
        cp --preserve=mode,ownership "$source" "$destination"
    fi
}

install -d -m 0700 "$backup_dir/units"
copy_if_present "$web_unit" "$backup_dir/units/xytheta-hmi-web.service"
copy_if_present "$settings_unit" "$backup_dir/units/xytheta-settings.service"
copy_if_present "$camera_unit" "$backup_dir/units/xytheta-camera.service"
copy_if_present "$display_power_unit" "$backup_dir/units/xytheta-display-power.service"
copy_if_present "$battery_guard_unit" "$backup_dir/units/xytheta-battery-guard.service"
copy_if_present "$battery_modules_file" "$backup_dir/units/xytheta-battery.conf"
copy_if_present "$kiosk_unit" "$backup_dir/units/xytheta-hmi-kiosk.service"
copy_if_present "$autostart_file" "$backup_dir/units/labwc-autostart"

camera_unit_was_present=0
camera_was_enabled=0
display_power_unit_was_present=0
display_power_was_enabled=0
battery_guard_unit_was_present=0
battery_guard_was_enabled=0
camera_env_created=0
if [[ -f "$camera_unit" ]]; then
    camera_unit_was_present=1
fi
if systemctl is-enabled --quiet "$camera_service" >/dev/null 2>&1; then
    camera_was_enabled=1
fi
if [[ -f "$display_power_unit" ]]; then
    display_power_unit_was_present=1
fi
if systemctl is-enabled --quiet "$display_power_service" >/dev/null 2>&1; then
    display_power_was_enabled=1
fi
if [[ -f "$battery_guard_unit" ]]; then
    battery_guard_unit_was_present=1
fi
if systemctl is-enabled --quiet "$battery_guard_service" >/dev/null 2>&1; then
    battery_guard_was_enabled=1
fi

previous_release=""
previous_was_directory=0
old_directory_moved=0
if [[ -L "$current_link" ]]; then
    previous_release=$(readlink -f "$current_link")
elif [[ -d "$current_link" ]]; then
    previous_release="$release_root/legacy-$release_id"
    previous_was_directory=1
    if [[ -e "$previous_release" ]]; then
        echo "Legacy rollback path already exists: $previous_release" >&2
        exit 1
    fi
else
    echo "Current HMI path is not a directory or symlink: $current_link" >&2
    exit 1
fi
if [[ -z "$previous_release" ]]; then
    echo "Previous HMI target could not be resolved." >&2
    exit 1
fi
if [[ "$previous_was_directory" -eq 0 && ! -d "$previous_release" ]]; then
    echo "Previous HMI release is unavailable for rollback." >&2
    exit 1
fi

activate_release() {
    local target=$1
    local next_link=/home/rpi/.xytheta-hmi-next
    ln -sfn "$target" "$next_link"
    chown -h root:root "$next_link"
    mv -Tf "$next_link" "$current_link"
}

run_user_systemctl() {
    runuser -u "$run_user" -- env \
        XDG_RUNTIME_DIR="/run/user/$run_uid" \
        DBUS_SESSION_BUS_ADDRESS="unix:path=/run/user/$run_uid/bus" \
        systemctl --user "$@"
}

stop_services() {
    systemctl stop "$display_power_service" >/dev/null 2>&1 || true
    run_user_systemctl stop "$kiosk_service" >/dev/null 2>&1 || true
    systemctl stop "$web_service" >/dev/null 2>&1 || true
    systemctl stop "$camera_service" >/dev/null 2>&1 || true
    systemctl stop "$settings_service" >/dev/null 2>&1 || true
    systemctl stop "$battery_guard_service" >/dev/null 2>&1 || true
}

start_services() {
    if [[ -f "$battery_guard_unit" ]]; then
        systemctl start "$battery_guard_service"
    fi
    systemctl start "$settings_service"
    if [[ -f "$camera_unit" ]]; then
        systemctl start "$camera_service"
    fi
    systemctl start "$web_service"
    run_user_systemctl daemon-reload
    run_user_systemctl restart "$kiosk_service"
    if [[ -f "$display_power_unit" ]]; then
        systemctl start "$display_power_service"
    fi
}

restore_units() {
    if [[ -f "$backup_dir/units/xytheta-hmi-web.service" ]]; then
        install -o root -g root -m 0644 \
            "$backup_dir/units/xytheta-hmi-web.service" "$web_unit"
    fi
    if [[ -f "$backup_dir/units/xytheta-settings.service" ]]; then
        install -o root -g root -m 0644 \
            "$backup_dir/units/xytheta-settings.service" "$settings_unit"
    fi
    if [[ -f "$backup_dir/units/xytheta-camera.service" ]]; then
        install -o root -g root -m 0644 \
            "$backup_dir/units/xytheta-camera.service" "$camera_unit"
    elif [[ "$camera_unit_was_present" -eq 0 ]]; then
        systemctl disable "$camera_service" >/dev/null 2>&1 || true
        rm -f -- "$camera_unit"
    fi
    if [[ -f "$backup_dir/units/xytheta-display-power.service" ]]; then
        install -o root -g root -m 0644 \
            "$backup_dir/units/xytheta-display-power.service" "$display_power_unit"
    elif [[ "$display_power_unit_was_present" -eq 0 ]]; then
        systemctl disable "$display_power_service" >/dev/null 2>&1 || true
        rm -f -- "$display_power_unit"
    fi
    if [[ -f "$backup_dir/units/xytheta-battery-guard.service" ]]; then
        install -o root -g root -m 0644 \
            "$backup_dir/units/xytheta-battery-guard.service" "$battery_guard_unit"
    elif [[ "$battery_guard_unit_was_present" -eq 0 ]]; then
        systemctl disable "$battery_guard_service" >/dev/null 2>&1 || true
        rm -f -- "$battery_guard_unit"
    fi
    if [[ -f "$backup_dir/units/xytheta-battery.conf" ]]; then
        install -d -m 0755 /etc/modules-load.d
        install -o root -g root -m 0644 \
            "$backup_dir/units/xytheta-battery.conf" "$battery_modules_file"
    else
        rm -f -- "$battery_modules_file"
    fi
    if [[ -f "$backup_dir/units/xytheta-hmi-kiosk.service" ]]; then
        install -o "$run_user" -g "$run_user" -m 0644 \
            "$backup_dir/units/xytheta-hmi-kiosk.service" "$kiosk_unit"
    fi
    if [[ -f "$backup_dir/units/labwc-autostart" ]]; then
        install -o "$run_user" -g "$run_user" -m 0755 \
            "$backup_dir/units/labwc-autostart" "$autostart_file"
    fi
}

rollback() {
    set +e
    echo "HMI OTA failed; restoring previous release and units." >&2
    stop_services
    if [[ "$previous_was_directory" -eq 1 && "$old_directory_moved" -eq 1 ]]; then
        rm -f -- "$current_link"
        mv "$previous_release" "$current_link"
    elif [[ "$previous_was_directory" -eq 0 ]]; then
        activate_release "$previous_release"
    fi
    restore_units
    if [[ "$camera_env_created" -eq 1 ]]; then
        rm -f -- "$camera_env"
    fi
    if [[ "$camera_unit_was_present" -eq 1 && "$camera_was_enabled" -eq 0 ]]; then
        systemctl disable "$camera_service" >/dev/null 2>&1 || true
    fi
    if [[ "$display_power_unit_was_present" -eq 1 && "$display_power_was_enabled" -eq 0 ]]; then
        systemctl disable "$display_power_service" >/dev/null 2>&1 || true
    fi
    if [[ "$battery_guard_unit_was_present" -eq 1 && "$battery_guard_was_enabled" -eq 0 ]]; then
        systemctl disable "$battery_guard_service" >/dev/null 2>&1 || true
    fi
    systemctl daemon-reload
    start_services
    journalctl -u "$web_service" -u "$settings_service" -u "$camera_service" \
        -u "$display_power_service" -u "$battery_guard_service" \
        -n 60 --no-pager >&2 || true
    run_user_systemctl status "$kiosk_service" --no-pager -n 30 >&2 || true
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

stop_services
if [[ "$previous_was_directory" -eq 1 ]]; then
    mv "$current_link" "$previous_release"
    chmod -R go-w "$previous_release"
    old_directory_moved=1
fi
activate_release "$release_dir"

install -o root -g root -m 0644 \
    "$release_dir/deploy/xytheta-hmi-web.service" "$web_unit"
install -o root -g root -m 0644 \
    "$release_dir/deploy/xytheta-settings.service" "$settings_unit"
install -o root -g root -m 0644 \
    "$release_dir/deploy/xytheta-camera.service" "$camera_unit"
install -o root -g root -m 0644 \
    "$release_dir/deploy/xytheta-display-power.service" "$display_power_unit"
install -o root -g root -m 0644 \
    "$release_dir/deploy/xytheta-battery-guard.service" "$battery_guard_unit"
install -d -o root -g root -m 0755 /etc/modules-load.d
install -o root -g root -m 0644 \
    "$release_dir/deploy/xytheta-battery.modules-load.conf" "$battery_modules_file"
install -d -o root -g root -m 0750 /etc/converter-v2
if [[ ! -f "$camera_env" ]]; then
    install -o root -g root -m 0640 \
        "$release_dir/deploy/camera.env" "$camera_env"
    camera_env_created=1
fi
install -d -o "$run_user" -g "$run_user" -m 0755 \
    /home/rpi/.config/systemd/user /home/rpi/.config/labwc
install -o "$run_user" -g "$run_user" -m 0644 \
    "$release_dir/deploy/xytheta-hmi-kiosk.service" "$kiosk_unit"
install -o "$run_user" -g "$run_user" -m 0755 \
    "$release_dir/deploy/labwc-autostart" "$autostart_file"

systemctl daemon-reload
systemctl enable "$web_service" "$settings_service" "$camera_service" \
    "$display_power_service" "$battery_guard_service" >/dev/null
run_user_systemctl daemon-reload
run_user_systemctl enable "$kiosk_service" >/dev/null
start_services

health_ok=0
for _ in $(seq 1 30); do
    if curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8766/ >/tmp/xytheta-hmi-health-index.html &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8766/desktop/ >/tmp/xytheta-hmi-health-desktop.html &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8766/api/settings/status >/tmp/xytheta-hmi-health-settings-proxy.json &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8766/api/sender/runtime-policy >/tmp/xytheta-hmi-health-runtime-policy.json &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8766/api/settings/screen-off >/tmp/xytheta-hmi-health-screen-off-proxy.json &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8766/api/camera/status >/tmp/xytheta-hmi-health-camera-proxy.json &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8768/healthz >/tmp/xytheta-hmi-health-camera.json &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8765/status >/tmp/xytheta-hmi-health-status.json &&
       curl --silent --show-error --fail --max-time 2 \
            http://127.0.0.1:8767/healthz >/tmp/xytheta-hmi-health-sender.json &&
       python3 -c 'import json; json.load(open("/tmp/xytheta-hmi-health-settings-proxy.json")); s=json.load(open("/tmp/xytheta-hmi-health-screen-off-proxy.json")); json.load(open("/tmp/xytheta-hmi-health-status.json")); json.load(open("/tmp/xytheta-hmi-health-sender.json")); a=json.load(open("/tmp/xytheta-hmi-health-camera.json")); c=json.load(open("/tmp/xytheta-hmi-health-camera-proxy.json")); p=json.load(open("/tmp/xytheta-hmi-health-runtime-policy.json")); assert type(s.get("minutes")) is int and a.get("status") == "ok" and isinstance(c.get("enabled"), bool) and c.get("connectionState") and p.get("runtimeControlsEnabled") is True and p.get("commissioningMacrosEnabled") is True' &&
       systemctl is-active --quiet "$web_service" "$settings_service" "$camera_service" "$display_power_service" "$battery_guard_service" &&
       run_user_systemctl is-active --quiet "$kiosk_service"; then
        health_ok=1
        break
    fi
    sleep 1
done

if [[ "$health_ok" -ne 1 ]]; then
    false
fi

source_status=$(curl --silent --output /dev/null --write-out "%{http_code}" \
    http://127.0.0.1:8766/server.py || true)
if [[ "$source_status" != "404" ]]; then
    echo "HMI source-file guard returned $source_status instead of 404." >&2
    false
fi

curl --silent --show-error --no-buffer --max-time 3 \
    http://127.0.0.1:8766/api/sender/events >/tmp/xytheta-hmi-health-events.txt || true
if ! grep -q "event: sender-state" /tmp/xytheta-hmi-health-events.txt; then
    echo "HMI sender SSE health check did not receive sender-state." >&2
    false
fi

if ! nmcli -t -f DEVICE,STATE device | grep -q '^wlan0:connected$'; then
    echo "Wi-Fi did not remain connected during HMI OTA." >&2
    false
fi
systemctl is-active --quiet ssh NetworkManager tailscaled converter-v2-sender.service

trap - ERR
committed=1

pruned_count=0
active_target=$(readlink -f "$current_link")
previous_target=$(readlink -f "$previous_release")
for candidate in "$release_root"/*; do
    [[ -e "$candidate" ]] || continue
    [[ -L "$candidate" || ! -d "$candidate" ]] && continue
    name=$(basename "$candidate")
    case "$name" in .*|*[!A-Za-z0-9._-]*) continue;; esac
    resolved=$(readlink -f "$candidate")
    [[ "$resolved" == "$release_root/"* ]] || continue
    [[ "$resolved" == "$active_target" ]] && continue
    [[ "$resolved" == "$previous_target" ]] && continue
    rm -rf -- "$resolved"
    pruned_count=$((pruned_count + 1))
done

install -m 0600 /dev/null "$backup_dir/install-result.json"
cat >"$backup_dir/install-result.json" <<EOF
{
  "releaseId": "$release_id",
  "archiveSha256": "$actual_sha256",
  "activeTarget": "$active_target",
  "previousTarget": "$previous_target",
  "installedAt": "$(date -u +%Y-%m-%dT%H:%M:%SZ)",
  "buildId": "$(cat "$release_dir/BUILD_ID")"
}
EOF

rm -f /tmp/xytheta-hmi-health-index.html \
    /tmp/xytheta-hmi-health-desktop.html \
    /tmp/xytheta-hmi-health-settings-proxy.json \
    /tmp/xytheta-hmi-health-screen-off-proxy.json \
    /tmp/xytheta-hmi-health-camera-proxy.json \
    /tmp/xytheta-hmi-health-camera.json \
    /tmp/xytheta-hmi-health-status.json \
    /tmp/xytheta-hmi-health-sender.json \
    /tmp/xytheta-hmi-health-events.txt

echo "Installed HMI release $release_id."
echo "Active target: $active_target"
echo "Previous target: $previous_target"
echo "Pruned older HMI releases: $pruned_count"
