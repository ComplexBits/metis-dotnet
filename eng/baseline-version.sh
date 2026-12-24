#!/usr/bin/env bash
# Prints the released version of a package that a new version must stay compatible with: the newest one on
# nuget.org that is not newer than the new version. Prereleases don't count. Prints nothing for a package
# that has no such release yet.
#
# Usage: eng/baseline-version.sh Metis.Net X.Y.Z[-suffix]
set -euo pipefail

usage='usage: baseline-version.sh <package ID> <new version>'
id="${1:?$usage}"
version="${2:?$usage}"
version="${version%%-*}"

index="$(mktemp)"
trap 'rm -f "$index"' EXIT
url="https://api.nuget.org/v3-flatcontainer/${id,,}/index.json"
status="$(curl --silent --show-error --retry 3 --output "$index" --write-out '%{http_code}' "$url")"
case "$status" in
  200) ;;
  404) exit 0 ;; # nuget.org doesn't know the package.
  *) echo "nuget.org answered $status to $url" >&2; exit 1 ;;
esac

releases="$(jq -r '.versions[] | select(contains("-") | not)' "$index" | sort -V)"
baseline=''
for release in $releases; do
  if [[ "$(sort -V <<<"$release"$'\n'"$version" | tail -n 1)" == "$version" ]]; then
    baseline="$release"
  fi
done
echo "$baseline"
