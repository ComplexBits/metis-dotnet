#!/usr/bin/env bash
# Checks that a packed Metis.Net .nupkg has everything a release needs:
# the managed assembly for each target framework, both native METIS libraries for each RID,
# the license and notice files, the README, SourceLink metadata, release notes, and a matching .snupkg.
#
# Usage: eng/verify-package.sh path/to/Metis.Net.X.Y.Z.nupkg
set -euo pipefail

nupkg="${1:?usage: verify-package.sh path/to/Metis.Net.X.Y.Z.nupkg}"
snupkg="${nupkg%.nupkg}.snupkg"

required=(
  lib/net8.0/Metis.Net.dll
  lib/net8.0/Metis.Net.xml
  lib/net10.0/Metis.Net.dll
  lib/net10.0/Metis.Net.xml
  runtimes/win-x64/native/metis.dll
  runtimes/win-x64/native/metis64.dll
  runtimes/win-arm64/native/metis.dll
  runtimes/win-arm64/native/metis64.dll
  runtimes/linux-x64/native/libmetis.so
  runtimes/linux-x64/native/libmetis64.so
  runtimes/linux-arm64/native/libmetis.so
  runtimes/linux-arm64/native/libmetis64.so
  runtimes/osx-x64/native/libmetis.dylib
  runtimes/osx-x64/native/libmetis64.dylib
  runtimes/osx-arm64/native/libmetis.dylib
  runtimes/osx-arm64/native/libmetis64.dylib
  LICENSE
  THIRD-PARTY-NOTICES.txt
  README.md
)

entries="$(unzip -Z1 "$nupkg")"
status=0
for file in "${required[@]}"; do
  if grep -qxF "$file" <<<"$entries"; then
    echo "ok       $file"
  else
    echo "MISSING  $file"
    status=1
  fi
done

nuspec="$(unzip -p "$nupkg" '*.nuspec')"
if grep -q '<repository type="git" url="https://github.com/[^"]*" [^>]*commit="[0-9a-f]\{40\}"' <<<"$nuspec"; then
  echo "ok       SourceLink repository metadata"
else
  echo "MISSING  SourceLink repository metadata (repository url and commit) in the nuspec"
  status=1
fi

if grep -q '<releaseNotes>' <<<"$nuspec"; then
  echo "ok       release notes"
else
  echo "MISSING  release notes (PackageReleaseNotes) in the nuspec"
  status=1
fi

if [[ -f "$snupkg" ]]; then
  echo "ok       $(basename "$snupkg")"
else
  echo "MISSING  symbol package $snupkg"
  status=1
fi

exit "$status"
