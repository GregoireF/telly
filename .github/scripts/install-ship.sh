#!/usr/bin/env bash
# Installs ship (GregoireF/ship-it) from its GitHub release, checked against the release's checksums.txt and its
# SLSA build provenance, and puts it on the PATH of the next steps. Used by labels.yml and triage.yml, which pass
# GH_TOKEN for `gh attestation verify`.
set -euo pipefail
version="${SHIP_VERSION:?set SHIP_VERSION}"
archive="ship_${version}_linux_amd64.tar.gz"
dir="$RUNNER_TEMP/ship"
mkdir -p "$dir"
cd "$dir"
base="https://github.com/GregoireF/ship-it/releases/download/v${version}"
curl -fsSL --retry 3 -o "$archive" "$base/$archive"
curl -fsSL --retry 3 -o checksums.txt "$base/checksums.txt"
grep -E "  ${archive}\$" checksums.txt | sha256sum -c -
gh attestation verify "$archive" --repo GregoireF/ship-it
tar -xzf "$archive" ship
echo "$dir" >> "$GITHUB_PATH"
