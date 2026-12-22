#!/usr/bin/env bash
# Packs the npm lint plugin package at one version into a folder, so the dev
# feed can keep it as a workflow artifact and the release can publish it.
#
#   .github/scripts/npm-pack.sh <out-dir> [<version>]
#
# The folder receives litespec-eslint-plugin-<version>.tgz. With no version,
# the manifest version is packed. The dev feed passes its dev version and the
# release its package version, so a candidate carries its -rc.<n> suffix.
set -euo pipefail

. "$(dirname "$0")/lib.sh"

if [ "$#" -lt 1 ] || [ "$#" -gt 2 ]; then
  echo "Usage: npm-pack.sh <out-dir> [<version>]" >&2
  exit 2
fi

repository="$(cd "$(dirname "$0")/../.." && pwd)"
out="$1"
version="${2:-$(manifest_version "$repository/litespec.manifest.yaml")}"

if [ -z "$version" ]; then
  echo "npm-pack.sh needs a version." >&2
  exit 2
fi

# Writes the version into a package.json without touching its other fields.
stamp_version() {
  node -e '
    const fs = require("fs");
    const file = process.argv[1];
    const record = JSON.parse(fs.readFileSync(file, "utf8"));
    record.version = process.argv[2];
    fs.writeFileSync(file, JSON.stringify(record, null, 2) + "\n");
  ' "$1" "$2"
}

mkdir -p "$out"
out_abs="$(cd "$out" && pwd)"

package_json="$repository/apps/eslint-plugin/package.json"
snapshot="$(mktemp)"
cp "$package_json" "$snapshot"
trap 'cp "$snapshot" "$package_json"; rm -f "$snapshot"' EXIT

stamp_version "$package_json" "$version"
pnpm --dir "$repository/apps/eslint-plugin" pack --pack-destination "$out_abs"

echo "Packed the npm package at $version:"
ls "$out_abs"/*.tgz
