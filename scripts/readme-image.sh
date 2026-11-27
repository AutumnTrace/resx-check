#!/usr/bin/env bash
# Renders docs/media/receipt-check.png, the README image, from the colored terminal output that
# scripts/smoke-package.sh captured from the installed package (artifacts/smoke/example.ansi):
# the ANSI colors become HTML spans and headless Chromium takes the screenshot.
#
#   CHROME=/path/to/chrome scripts/readme-image.sh [example.ansi]
set -euo pipefail

repo=$(cd "$(dirname "$0")/.." && pwd)
ansi=${1:-$repo/artifacts/smoke/example.ansi}
chrome=${CHROME:?set CHROME to a Chromium or Chrome executable}
work="$repo/artifacts/readme-image"
mkdir -p "$work" "$repo/docs/media"

command='dotnet resx-check Resources/ --base Strings.resx --cultures ro,ru'
lines=$(($(wc -l < "$ansi") + 1))
longest=$(perl -pe 's/\e\[[0-9;]*m//g' "$ansi" | awk -v c="ReceiptApp> $command" 'BEGIN { m = length(c) } { if (length($0) > m) m = length($0) } END { print m }')
width=$((longest * 83 / 10 + 56))
height=$((lines * 22 + 58))

{
  cat <<EOF
<!doctype html>
<html><head><meta charset="utf-8"><style>
  html, body { margin: 0; background: #16181d; }
  pre { margin: 0; padding: 18px 24px; color: #d6d9de; font: 15px/22px Consolas, "Cascadia Mono", "DejaVu Sans Mono", monospace; }
  .prompt { color: #8b93a1; } .cmd { color: #f2f3f5; }
  .b { font-weight: bold; color: #f2f3f5; } .dim { color: #8b93a1; }
  .red { color: #ff6b6b; font-weight: bold; } .green { color: #5fd38d; font-weight: bold; } .yellow { color: #e8c547; }
</style></head><body><pre><span class="prompt">ReceiptApp&gt; </span><span class="cmd">$command</span>
EOF
  perl -CSD -pe '
    s/&/&amp;/g; s/</&lt;/g; s/>/&gt;/g;
    s/\e\[1;31m/<span class="red">/g; s/\e\[1;32m/<span class="green">/g; s/\e\[33m/<span class="yellow">/g;
    s/\e\[1m/<span class="b">/g; s/\e\[2m/<span class="dim">/g; s/\e\[0m/<\/span>/g;
  ' "$ansi"
  echo '</pre></body></html>'
} > "$work/terminal.html"

html_path=$work/terminal.html
png_path=$repo/docs/media/receipt-check.png
if command -v cygpath > /dev/null; then
  html_path=$(cygpath -m "$html_path")
  png_path=$(cygpath -m "$png_path")
fi

"$chrome" --headless --disable-gpu --hide-scrollbars --force-device-scale-factor=2 \
  --window-size="$width,$height" --screenshot="$png_path" "file:///${html_path#/}" > /dev/null 2>&1
echo "readme-image: $png_path (${width}x${height} CSS px at 2x)"
