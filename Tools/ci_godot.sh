#!/usr/bin/env bash
# Install the exact Mono editor and matching export templates on a Linux x64 runner.
set -euo pipefail
root="${RUNNER_TEMP:?}/godot-4.8"
mkdir -p "$root"
cd "$root"
fetch() {
    curl --fail --location --retry 4 --retry-all-errors --silent --show-error \
        "https://github.com/godotengine/godot-builds/releases/download/4.8-stable/$1" -o "$1"
    echo "$2  $1" | sha256sum --check -
}
editor=Godot_v4.8-stable_mono_linux_x86_64.zip
pack=Godot_v4.8-stable_mono_export_templates.tpz
fetch "$editor" f470bda737ca82c46049b8a94886f56242652b3d65e3dae40606a34a53d60324
fetch "$pack" f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd
unzip -q "$editor"
unzip -q "$pack"
test "$(tr -d '\r\n' < templates/version.txt)" = 4.8.stable.mono
dest="${XDG_DATA_HOME:-$HOME/.local/share}/godot/export_templates"
mkdir -p "$dest"
mv templates "$dest/4.8.stable.mono"
godot="$(find "$root" -type f -name 'Godot*_linux.x86_64' -print -quit)"
test -n "$godot"
chmod +x "$godot"
dotnet nuget add source "$(dirname "$godot")/GodotSharp/Tools/nupkgs" --name IronFrontGodot
"$godot" --headless --version
echo "GODOT=$godot" >> "$GITHUB_ENV"
