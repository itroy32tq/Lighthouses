#!/usr/bin/env bash
# Unity needs a .meta next to every file and folder of a package: a missing one changes the GUID
# on the next import and breaks references. Checks the core package against the files in git.
set -euo pipefail

root="${1:-Packages/com.lighthouses.core}"
cd "$(git rev-parse --show-toplevel)"

# quotePath=false keeps non-ASCII paths as they are instead of quoted octal escapes.
files="$(git -c core.quotePath=false ls-files -- "$root")"
if [ -z "$files" ]; then
    echo "no tracked files under $root"
    exit 1
fi

# Unity does not import hidden paths (a segment that starts with "." or ends with "~", such as
# Documentation~ or .gitkeep), so it writes no .meta for them.
hidden='(^|/)\.[^/]*(/|$)|~(/|$)'
visible="$(grep -Ev "$hidden" <<<"$files" || true)"
status=0

# Every asset (a file that is not itself a .meta, and every folder below the root) needs its .meta.
assets="$( { grep -v '\.meta$' <<<"$visible" || true; } ; \
           sed -n 's#/[^/]*$##p' <<<"$visible" | sort -u | grep -v "^$root\$" | grep "^$root/" || true)"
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
    # Literal prefix match: the path may contain regex characters.
    if ! grep -qxF "$asset" <<<"$files" && ! awk -v p="$asset/" 'index($0, p) == 1 { found = 1; exit } END { exit !found }' <<<"$files"; then
        echo "orphan .meta: $meta"
        status=1
    fi
done <<<"$(grep '\.meta$' <<<"$files" || true)"

exit $status
