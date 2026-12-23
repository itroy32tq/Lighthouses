#!/usr/bin/env bash
# Unity needs a .meta next to every file and folder of a package: a missing one changes the GUID
# on the next import and breaks references. Checks the core package against the files in git.
set -euo pipefail

root="${1:-Packages/com.lighthouses.core}"
cd "$(git rev-parse --show-toplevel)"

files="$(git ls-files -- "$root")"
status=0

# Every asset (a file that is not itself a .meta, and every folder below the root) needs its .meta.
assets="$( { grep -v '\.meta$' <<<"$files" || true; } ; \
           sed -n 's#/[^/]*$##p' <<<"$files" | sort -u | grep -v "^$root\$" | grep "^$root/" || true)"
while IFS= read -r asset; do
    [ -z "$asset" ] && continue
    if ! grep -qxF "$asset.meta" <<<"$files"; then
        echo "missing .meta: $asset"
        status=1
    fi
done <<<"$(sort -u <<<"$assets")"

# Every .meta needs its asset: an orphan stays behind when a file is deleted without its .meta.
while IFS= read -r meta; do
    [ -z "$meta" ] && continue
    asset="${meta%.meta}"
    if ! grep -qxF "$asset" <<<"$files" && ! grep -q "^$asset/" <<<"$files"; then
        echo "orphan .meta: $meta"
        status=1
    fi
done <<<"$(grep '\.meta$' <<<"$files" || true)"

exit $status
