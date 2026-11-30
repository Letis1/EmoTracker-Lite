#!/usr/bin/env bash
set -euo pipefail

version="${1:?Pass the archive version}"
bundle_version="${2:-0.0.0}"
work_dir="$(mktemp -d "${RUNNER_TEMP:-${TMPDIR:-/tmp}}/emotracker-macos.XXXXXXXX")"
iconset="$work_dir/EmoTracker.iconset"
mkdir -p "$iconset" dist

python3 -m venv "$work_dir/venv"
python="$work_dir/venv/bin/python"
"$python" -m pip install --quiet Pillow
"$python" - "$iconset" <<'PY'
import sys
from pathlib import Path

from PIL import Image, ImageDraw

iconset = Path(sys.argv[1])
with Image.open("EmoTracker/emohead_icon_transparent_7h3_icon.ico") as ico:
    ico.size = max(ico.info.get("sizes", [ico.size]))
    source = ico.convert("RGBA")


def make_icon(size):
    background = Image.new("RGBA", (size, size))
    draw = ImageDraw.Draw(background)
    draw.rounded_rectangle(
        (0, 0, size - 1, size - 1), radius=max(size // 5, 4), fill=(0, 0, 0, 255)
    )
    background.paste(source.resize((size, size), Image.Resampling.LANCZOS), (0, 0))
    return background


for size in (16, 32, 128, 256, 512):
    make_icon(size).save(iconset / f"icon_{size}x{size}.png")
    make_icon(size * 2).save(iconset / f"icon_{size}x{size}@2x.png")
PY
iconutil -c icns "$iconset" -o "$work_dir/EmoTracker.icns"

package_macos() {
    local rid="$1"
    local arch="$2"
    local publish_dir="publish/$rid"
    if [[ "$(lipo -archs "$publish_dir/EmoTrackerLite")" != "$arch" ]]; then
        echo "Unexpected architecture in $publish_dir/EmoTrackerLite; expected $arch" >&2
        exit 1
    fi

    local bundle_dir="$work_dir/$rid"
    local app="$bundle_dir/EmoTracker Lite.app"
    mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
    # Copy the entire publish output from the same runtime identifier.
    cp -R "$publish_dir/." "$app/Contents/MacOS/"
    cp EmoTracker/macOS/Info.plist "$app/Contents/"
    plutil -replace CFBundleVersion -string "$bundle_version" "$app/Contents/Info.plist"
    plutil -replace CFBundleShortVersionString -string "$bundle_version" "$app/Contents/Info.plist"
    cp "$work_dir/EmoTracker.icns" "$app/Contents/Resources/"
    chmod +x "$app/Contents/MacOS/EmoTrackerLite"
    codesign --force --deep -s - "$app"
    tar -czf "dist/EmoTrackerLite-$version-$rid.tar.gz" -C "$bundle_dir" "EmoTracker Lite.app"
}

package_macos osx-x64 x86_64
package_macos osx-arm64 arm64
