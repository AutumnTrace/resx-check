#!/usr/bin/env bash
# Builds the release assets for the committed revision into artifacts/release:
#   resx-check.<version>.nupkg                  the .NET tool package
#   resx-check-example-<version>.zip            examples/ReceiptApp with its tool manifest
#   resx-check-example-report-<version>.json    the example's JSON report from the installed package
#   resx-check-example-report-<version>.txt     the same run as terminal text
#   SHA256SUMS
#
#   scripts/build-release.sh [tag]
#
# With a tag (as the release workflow passes it), the tag must be v<Version> from
# Directory.Build.props and docs/releases/<tag>.md must exist. Run the tests first; the
# release workflow does.
set -euo pipefail

repo=$(cd "$(dirname "$0")/.." && pwd)
cd "$repo"
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
tag=${1:-}

if [ -n "$tag" ]; then
  [ "$tag" = "v$version" ] || { echo "release: tag $tag does not match Version $version in Directory.Build.props" >&2; exit 1; }
fi
[ -f "docs/releases/v$version.md" ] || { echo "release: docs/releases/v$version.md is missing" >&2; exit 1; }
grep -q "^## $version\$" CHANGELOG.md || { echo "release: CHANGELOG.md has no '## $version' section" >&2; exit 1; }

rm -rf artifacts/package artifacts/smoke artifacts/release
dotnet pack src/ResxCheck -c Release -o artifacts/package --nologo
scripts/smoke-package.sh artifacts/package artifacts/smoke

mkdir -p artifacts/release
cp "artifacts/package/resx-check.$version.nupkg" artifacts/release/
# A tree has no date of its own; stamp the entries with the commit date so the zip is reproducible.
git archive --format=zip --prefix=ReceiptApp/ --mtime="$(git log -1 --format=%cI)" \
  -o"artifacts/release/resx-check-example-$version.zip" HEAD:examples/ReceiptApp
cp artifacts/smoke/resx-check-example-report.json "artifacts/release/resx-check-example-report-$version.json"
cp artifacts/smoke/resx-check-example-report.txt "artifacts/release/resx-check-example-report-$version.txt"
(cd artifacts/release && sha256sum -- * > SHA256SUMS)

echo "release: assets for $version"
ls -l artifacts/release
