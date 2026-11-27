#!/usr/bin/env bash
# Installs the packed resx-check from a local feed into fresh folders and runs the README's
# headline command against the example app, comparing the output with the golden reports.
#
#   scripts/smoke-package.sh [feed-dir] [out-dir]
#
# Uses only committed files (git archive), so commit before running it. Packages are restored into
# a private NUGET_PACKAGES folder and the SDK keeps its local-tool resolver cache in a private
# DOTNET_CLI_HOME, so a stale copy can never stand in for the freshly packed one and nothing is left
# behind that points at the deleted temp folder. Writes the example reports to out-dir.
set -euo pipefail

repo=$(cd "$(dirname "$0")/.." && pwd)
feed=$(cd "${1:-$repo/artifacts/package}" && pwd)
mkdir -p "${2:-$repo/artifacts/smoke}"
out=$(cd "${2:-$repo/artifacts/smoke}" && pwd)
version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' "$repo/Directory.Build.props")
golden="$repo/tests/ResxCheck.Tests/Golden"
headline=(Resources/ --base Strings.resx --cultures ro,ru)

# dotnet on Windows needs C:/... paths, not the /c/... form Git Bash uses.
native() { if command -v cygpath > /dev/null; then cygpath -m "$1"; else printf "%s" "$1"; fi; }

work=$(mktemp -d -t resx-check-smoke.XXXXXX)
trap 'rm -rf "$work"' EXIT
feed=$(native "$feed")
export NUGET_PACKAGES="$(native "$work/nuget-packages")"
export DOTNET_CLI_HOME="$(native "$work/cli-home")"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

fail() { echo "smoke: FAIL: $*" >&2; exit 1; }

# Runs the headline command in the current folder; expects exit code 1 and the golden output.
check_headline() {
  local label=$1 code
  set +e
  dotnet resx-check "${headline[@]}" --color never > "$out/$label.txt"
  code=$?
  set -e
  [ "$code" -eq 1 ] || fail "$label: expected exit code 1, got $code"
  diff -u "$golden/receipt-report.txt" "$out/$label.txt" || fail "$label: text output differs from the golden file"

  set +e
  dotnet resx-check "${headline[@]}" --format json > "$out/$label.json"
  code=$?
  set -e
  [ "$code" -eq 1 ] || fail "$label: expected exit code 1 for --format json, got $code"
  diff -u "$golden/receipt-report.json" "$out/$label.json" || fail "$label: JSON output differs from the golden file"
  echo "smoke: $label: exit 1, text and JSON match the golden reports"
}

echo "smoke: resx-check $version from $feed"

# 1. A brand-new folder: new tool manifest, install from the local feed, then the headline run.
mkdir -p "$work/fresh/Resources"
git -C "$repo" archive HEAD:examples/ReceiptApp/Resources | tar -x -C "$work/fresh/Resources"
cd "$work/fresh"
dotnet new tool-manifest > /dev/null
dotnet tool install resx-check --version "$version" --add-source "$feed" > /dev/null
[ "$(dotnet resx-check --version)" = "resx-check $version" ] || fail "fresh: --version does not report $version"
check_headline fresh

# 2. The example app as shipped in the release zip: its committed tool manifest, restored from the feed.
mkdir "$work/example"
git -C "$repo" archive HEAD:examples/ReceiptApp | tar -x -C "$work/example"
cd "$work/example"
dotnet tool restore --add-source "$feed" > /dev/null
check_headline example

# 3. Usage errors exit 2 from the installed tool too.
set +e
dotnet resx-check Resources/ --cultures ro,ru > /dev/null 2>&1
code=$?
set -e
[ "$code" -eq 2 ] || fail "missing --base: expected exit code 2, got $code"
echo "smoke: invalid invocation exits 2"

# Colored output for the README image, from the installed tool.
dotnet resx-check "${headline[@]}" --color always > "$out/example.ansi" || true

cp "$out/example.json" "$out/resx-check-example-report.json"
cp "$out/example.txt" "$out/resx-check-example-report.txt"
echo "smoke: OK"
