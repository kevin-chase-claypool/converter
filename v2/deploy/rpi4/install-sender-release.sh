#!/usr/bin/env bash
set -euo pipefail

archive=${1:?archive path is required}
release_id=${2:?release id is required}
expected_sha256=${3:?archive sha256 is required}
no_restart=${4:-0}
service_name=converter-v2-sender.service
install_root=/opt/converter-v2
release_root=$install_root/sender-releases
release_dir=$release_root/$release_id
current_link=$install_root/sender
state_dir=/var/lib/converter-v2/sender
env_file=/etc/converter-v2/sender.env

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
    echo "Archive checksum mismatch." >&2
    exit 1
fi

if ! command -v curl >/dev/null 2>&1; then
    echo "curl is required for the service health check." >&2
    exit 1
fi

if ! id converter >/dev/null 2>&1; then
    useradd --system --home "$state_dir" --shell /usr/sbin/nologin converter
fi
install -d -o converter -g converter -m 0750 "$state_dir"
# This release is mock-only and must not have serial-device access. Grant
# dialout only in a later installer after the controller transport and safety
# acceptance tests have been completed.
if id -nG converter | tr ' ' '\n' | grep -qx dialout; then
    gpasswd -d converter dialout >/dev/null
fi

install -d -m 0755 "$install_root" "$release_root"
if [[ -e "$release_dir" ]]; then
    echo "Release directory already exists: $release_dir" >&2
    exit 1
fi
staging_dir="$release_root/.staging-$release_id"
rm -rf -- "$staging_dir"
install -d -m 0755 "$staging_dir"
trap 'rm -rf -- "$staging_dir"' EXIT
tar -xzf "$archive" -C "$staging_dir"
test -f "$staging_dir/ConverterV2.Sender.Service"
test -f "$staging_dir/deploy/converter-v2-sender.service"
chown -R root:root "$staging_dir"
chmod 0755 "$staging_dir/ConverterV2.Sender.Service"
mv "$staging_dir" "$release_dir"
trap - EXIT

previous_release=""
if [[ -L "$current_link" ]]; then
    previous_release=$(readlink -f "$current_link")
elif [[ -d "$current_link" ]]; then
    legacy_release="$release_root/legacy-$release_id"
    mv "$current_link" "$legacy_release"
    previous_release=$legacy_release
fi

activate_release() {
    next_link="$install_root/.sender-next"
    ln -sfn "$1" "$next_link"
    mv -Tf "$next_link" "$current_link"
}

install -m 0644 "$release_dir/deploy/converter-v2-sender.service" "/etc/systemd/system/$service_name"
install -d -m 0755 /etc/converter-v2
if [[ ! -f "$env_file" ]]; then
    env_temp="/etc/converter-v2/.sender.env.$release_id"
    trap 'rm -f -- "$env_temp"' EXIT
    if command -v openssl >/dev/null 2>&1; then
        token=$(openssl rand -hex 32)
    else
        token=$(od -An -N32 -tx1 /dev/urandom | tr -d ' \n')
    fi
    {
        echo "CONVERTER_V2_SENDER_TOKEN=$token"
        echo "Sender__Urls=http://127.0.0.1:8767"
        echo "Sender__MaxJobBytes=8388608"
        echo "Sender__StateDirectory=/var/lib/converter-v2/sender"
        echo "Sender__MaxPersistedJobs=64"
        echo "Sender__MaxPersistedStorageBytes=268435456"
        echo "Sender__OwnerLeaseTtlSeconds=60"
        echo "Sender__ControllerProbe__Enabled=false"
        echo "Sender__ControllerProbe__Host=10.10.10.2"
        echo "Sender__ControllerProbe__Port=23"
        echo "Sender__ControllerProbe__PollIntervalMs=500"
        echo "Sender__ControllerProbe__ConnectTimeoutMs=2000"
        echo "Sender__ControllerProbe__BannerTimeoutMs=1000"
        echo "Sender__ControllerProbe__StatusTimeoutMs=1000"
        echo "Sender__ControllerProbe__StaleAfterMs=2000"
        echo "Sender__ControllerProbe__ReconnectDelayMs=3000"
    } >"$env_temp"
    chmod 0600 "$env_temp"
    mv -f "$env_temp" "$env_file"
    trap - EXIT
    echo "Generated $env_file. Read the service token with sudo when configuring clients."
else
    chown root:root "$env_file"
    chmod 0600 "$env_file"
fi

systemctl daemon-reload
systemctl enable "$service_name" >/dev/null
activate_release "$release_dir"

rollback_and_fail() {
    echo "${1:-Sender verification failed.}" >&2
    if [[ -n "$previous_release" && -d "$previous_release" ]]; then
        echo "Rolling back to $previous_release" >&2
        activate_release "$previous_release"
        systemctl restart "$service_name" || true
    else
        systemctl disable --now "$service_name" || true
    fi
    journalctl -u "$service_name" -n 50 --no-pager >&2 || true
    exit 1
}

if [[ "$no_restart" != "1" ]]; then
    if ! systemctl restart "$service_name"; then
        rollback_and_fail "Sender service failed to restart."
    fi

    health_ok=0
    for _ in $(seq 1 30); do
        health=$(curl --silent --show-error --max-time 2 http://127.0.0.1:8767/healthz || true)
        if { [[ "$health" == *'"serviceMode":"mock"'* ]] ||
             [[ "$health" == *'"serviceMode":"grblhal-telnet"'* ]]; } &&
           { [[ "$health" == *'"hasHardwareAuthority":false'* ]] ||
             [[ "$health" == *'"hasHardwareAuthority":true'* ]]; } &&
           [[ "$health" == *'"controllerProbe":'* ]]; then
            health_ok=1
            break
        fi
        sleep 1
    done

    if [[ "$health_ok" -ne 1 ]]; then
        rollback_and_fail "Sender health check failed."
    fi

    pruner="$release_dir/deploy/prune-sender-releases.sh"
    if [[ ! -f "$pruner" ]]; then
        echo "Release pruner is missing from $release_dir." >&2
        exit 1
    fi
    active_target=$(readlink -f "$current_link")
    rollback_target=""
    if [[ -n "$previous_release" && -d "$previous_release" ]]; then
        rollback_target=$(readlink -f "$previous_release")
    fi
    bash "$pruner" "$release_root" "$active_target" "$rollback_target"
else
    echo "No-restart mode: sender release pruning skipped until a health-verified activation."
fi

echo "Installed Converter V2 sender release $release_id."
echo "Service health verified with the preserved environment configuration."
echo "Token file: $env_file (mode 0600)"
