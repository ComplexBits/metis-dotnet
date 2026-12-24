#!/usr/bin/env bash
# Checks that the .nupkg of Metis.Net or of another package in src/ has everything a release needs:
# the managed assembly for each target framework, the license, the README, SourceLink metadata, release
# notes, and a matching .snupkg. Metis.Net also needs both native METIS libraries for each RID and the
# notice file. The other packages need a dependency on the Metis.Net of the same version instead.
#
# Usage: eng/verify-package.sh path/to/Metis.Net.X.Y.Z.nupkg
set -euo pipefail

nupkg="${1:?usage: verify-package.sh path/to/Metis.Net.X.Y.Z.nupkg}"
snupkg="${nupkg%.nupkg}.snupkg"

entries="$(unzip -Z1 "$nupkg")"
nuspec="$(unzip -p "$nupkg" '*.nuspec')"
id="$(sed -n 's:.*<id>\(.*\)</id>.*:\1:p' <<<"$nuspec")"
version="$(sed -n 's:.*<version>\(.*\)</version>.*:\1:p' <<<"$nuspec")"

required=(
  "lib/net8.0/$id.dll"
  "lib/net8.0/$id.xml"
  "lib/net10.0/$id.dll"
  "lib/net10.0/$id.xml"
  LICENSE
  README.md
)
required_in_metis_net=(
  runtimes/win-x64/native/metis.dll
  runtimes/win-x64/native/metis64.dll
  runtimes/win-arm64/native/metis.dll
  runtimes/win-arm64/native/metis64.dll
  runtimes/linux-x64/native/libmetis.so
  runtimes/linux-x64/native/libmetis64.so
  runtimes/linux-arm64/native/libmetis.so
  runtimes/linux-arm64/native/libmetis64.so
  runtimes/linux-musl-x64/native/libmetis.so
  runtimes/linux-musl-x64/native/libmetis64.so
  runtimes/linux-musl-arm64/native/libmetis.so
  runtimes/linux-musl-arm64/native/libmetis64.so
  runtimes/osx-x64/native/libmetis.dylib
  runtimes/osx-x64/native/libmetis64.dylib
  runtimes/osx-arm64/native/libmetis.dylib
  runtimes/osx-arm64/native/libmetis64.dylib
  THIRD-PARTY-NOTICES.txt
)
if [[ "$id" == Metis.Net ]]; then
  required+=("${required_in_metis_net[@]}")
fi

status=0
for file in "${required[@]}"; do
  if grep -qxF "$file" <<<"$entries"; then
    echo "ok       $file"
  else
    echo "MISSING  $file"
    status=1
  fi
done

if [[ "$id" != Metis.Net ]]; then
  # One dependency group for each target framework.
  if [[ "$(grep -cF "<dependency id=\"Metis.Net\" version=\"$version\"" <<<"$nuspec")" == 2 ]]; then
    echo "ok       dependency on Metis.Net $version"
  else
    echo "MISSING  dependency on Metis.Net $version for each target framework in the nuspec"
    status=1
  fi
fi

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
