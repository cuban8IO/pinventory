#!/usr/bin/env bash
# Builds the self-contained Linux packages used by the installer.
#   deploy/package.sh <version> [output-dir]
# Produces pinventory-linux-x64.tar.gz, pinventory-linux-arm64.tar.gz and install.sh (+ SHA256SUMS).
# The "update" command runs the install.sh of the release only if it matches SHA256SUMS.
set -euo pipefail

VERSION=${1:?version required, e.g. 1.0.0}
OUT=${2:-dist}
ROOT=$(cd "$(dirname "$0")/.." && pwd)
mkdir -p "$OUT"
OUT=$(cd "$OUT" && pwd)

for rid in linux-x64 linux-arm64; do
  stage=$(mktemp -d)
  chmod 755 "$stage"   # mktemp creates 0700 – the archive root must be readable for the service user
  dotnet publish "$ROOT/src/Pinventory/Pinventory.csproj" -c Release -r "$rid" --self-contained true \
    -p:Version="$VERSION" -p:DebugType=none -o "$stage"
  echo "$VERSION" > "$stage/VERSION"
  rm -f "$stage"/appsettings.Development.json
  tar -czf "$OUT/pinventory-$rid.tar.gz" -C "$stage" .
  rm -rf "$stage"
  echo "Built $OUT/pinventory-$rid.tar.gz"
done

cp "$ROOT/deploy/install.sh" "$OUT/install.sh"
(cd "$OUT" && sha256sum pinventory-*.tar.gz install.sh > SHA256SUMS)
