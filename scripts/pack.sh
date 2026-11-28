#!/usr/bin/env bash
# Builds Release and packs it into dist/<id>_<version>.pext with Playnite's Toolbox.exe.
set -euo pipefail

PLAYNITE_DIR="${PLAYNITE_DIR:-$(cygpath -u "$LOCALAPPDATA")/Playnite}"
if [[ ! -f "$PLAYNITE_DIR/Toolbox.exe" ]]; then
    echo "Toolbox.exe not found in $PLAYNITE_DIR (set PLAYNITE_DIR)" >&2
    exit 1
fi

cd "$(dirname "${BASH_SOURCE[0]}")/.."

dotnet build -c Release

mkdir -p dist
rm -f dist/*.pext

if ! "$PLAYNITE_DIR/Toolbox.exe" pack \
    "$(cygpath -w src/ShowTaskbar/bin/Release/net462)" "$(cygpath -w dist)"; then
    echo "Toolbox.exe pack failed" >&2
    exit 1
fi

shopt -s nullglob
pexts=(dist/*.pext)
shopt -u nullglob
if [[ ${#pexts[@]} -ne 1 ]]; then
    echo "Expected exactly one .pext in dist/, found ${#pexts[@]}" >&2
    exit 1
fi
pext="${pexts[0]}"

listing="$(unzip -l "$pext")"
echo "$listing"

# Entry names only: unzip -l rows are "length date time name".
entries="$(unzip -Z1 "$pext")"

if grep -Eqi '(^|/)Playnite[^/]*\.dll$|\.sln$' <<<"$entries"; then
    echo "Package contains forbidden files (Playnite*.dll or *.sln)" >&2
    exit 1
fi
for required in extension.yaml ShowTaskbar.dll; do
    if ! grep -qx "$required" <<<"$entries"; then
        echo "Package is missing $required" >&2
        exit 1
    fi
done

echo "$pext"
