#!/usr/bin/env bash
set -euo pipefail

release_root=${1:?release root is required}
active_release=${2:?active release is required}
rollback_release=${3:-}

release_root=$(readlink -f "$release_root")
active_release=$(readlink -f "$active_release")
if [[ -n "$rollback_release" ]]; then
    rollback_release=$(readlink -f "$rollback_release")
fi

if [[ ! -d "$release_root" ]]; then
    echo "Release root does not exist: $release_root" >&2
    exit 1
fi
if [[ "$active_release" != "$release_root/"* ]]; then
    echo "Active release is outside the release root: $active_release" >&2
    exit 1
fi
if [[ -n "$rollback_release" && ! -d "$rollback_release" ]]; then
    echo "Rollback release does not exist: $rollback_release" >&2
    exit 1
fi

pruned_count=0
for candidate in "$release_root"/*; do
    [[ -e "$candidate" ]] || continue
    if [[ -L "$candidate" || ! -d "$candidate" ]]; then
        continue
    fi

    name=$(basename "$candidate")
    case "$name" in
        .*|*[!A-Za-z0-9._-]*)
            continue
            ;;
    esac

    resolved=$(readlink -f "$candidate")
    if [[ "$resolved" != "$release_root/"* ]]; then
        echo "Skipping release outside the release root: $resolved" >&2
        continue
    fi
    if [[ "$resolved" == "$active_release" ]]; then
        continue
    fi
    if [[ -n "$rollback_release" && "$resolved" == "$rollback_release" ]]; then
        continue
    fi

    rm -rf -- "$resolved"
    pruned_count=$((pruned_count + 1))
    echo "Pruned sender release: $resolved"
done

echo "PRUNED_COUNT=$pruned_count"
echo "KEPT_ACTIVE=$active_release"
if [[ -n "$rollback_release" ]]; then
    echo "KEPT_ROLLBACK=$rollback_release"
fi
