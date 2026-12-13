#!/usr/bin/env bash
set -euo pipefail

script_dir=$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")" && pwd)
pruner="$script_dir/prune-sender-releases.sh"
test_root=$(mktemp -d)
trap 'rm -rf -- "$test_root"' EXIT

release_root="$test_root/sender-releases"
mkdir -p \
    "$release_root/active" \
    "$release_root/previous" \
    "$release_root/older-a" \
    "$release_root/older-b"
touch "$release_root/not-a-release-file"
ln -s "$test_root/outside" "$release_root/external-link"
mkdir -p "$test_root/outside"
touch "$test_root/outside/keep"

output=$(
    bash "$pruner" \
        "$release_root" \
        "$release_root/active" \
        "$release_root/previous"
)

[[ -d "$release_root/active" ]]
[[ -d "$release_root/previous" ]]
[[ ! -e "$release_root/older-a" ]]
[[ ! -e "$release_root/older-b" ]]
[[ -f "$release_root/not-a-release-file" ]]
[[ -L "$release_root/external-link" ]]
[[ -f "$test_root/outside/keep" ]]
[[ "$output" == *"PRUNED_COUNT=2"* ]]

echo "Sender release pruning tests passed."
