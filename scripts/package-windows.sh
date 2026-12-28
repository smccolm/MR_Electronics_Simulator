#!/usr/bin/env bash
# Run in an isolated Linux build environment. GODOT points to the 4.8 .NET editor.
set -euo pipefail
: "${GODOT:?Set GODOT to the Godot .NET executable}"
: "${RUNNER_TEMP:?Set RUNNER_TEMP to an empty scratch directory}"
root="$(pwd)"
work="$(mktemp -d "$RUNNER_TEMP/mr-export-XXXXXX")"
export XDG_DATA_HOME="$work/data"
templates="$XDG_DATA_HOME/godot/export_templates/4.8.stable.mono"
destination="$root/artifacts/windows"
mkdir -p "$templates" "$destination"
curl -fsSL --retry 3 'https://github.com/godotengine/godot-builds/releases/download/4.8-stable/Godot_v4.8-stable_mono_export_templates.tpz' -o "$work/templates.tpz"
echo "f2c760514f465d963bd50a213e3f13c8eac1dd225cd2ed1985f854e80ff79cfd  $work/templates.tpz" | sha256sum -c -
unzip -q -j "$work/templates.tpz" 'templates/windows*' 'templates/version.txt' -d "$templates"
"$GODOT" --headless --path src/GodotClient --export-release "Windows Desktop" "$destination/MRLab.exe"
test -s "$destination/MRLab.exe"
test -s "$destination/MRLab.pck"
python3 tests/windows_icons.py "$destination"
# Unmodified upstream notices from godotengine/godot at 6b1d9928daae3867beddb1110a99468b4b09cf34.
for notice in LICENSE COPYRIGHT; do
  cp "third_party/godot/$notice.txt" "$destination/GODOT-$notice.txt"
done
cp docs/START-HERE.txt workers/Firmware/LICENSE.wasmtime.txt scripts/Install-Shortcuts.ps1 "$destination/"
mkdir -p "$destination/guides" "$destination/examples"
cp docs/*.md docs/*.asm docs/m7-benchmark.csv "$destination/guides/"
# Keep the overview and roadmap links usable in the extracted offline copy.
sed 's#(docs/#(guides/#g' README.md > "$destination/README.md"
sed 's#(docs/#(guides/#g' ROADMAP.md > "$destination/ROADMAP.md"
cp -r docs/figures "$destination/guides/"
cp "$RUNNER_TEMP/workshop-examples/"*.mrlab fixtures/library/divider.cir scripts/Blink.ps1 scripts/Carry.ps1 scripts/Byte.ps1 scripts/Bench-OS.ps1 "$destination/examples/"
# Keep the editable timer example accessible from the offline guides.
cp docs/555-DC-blinker.mrlab "$destination/examples/"
sed -i 's#(555-DC-blinker.mrlab)#(../examples/555-DC-blinker.mrlab)#g' "$destination/guides/build.md" "$destination/guides/timers.md"
sed -i 's#(guides/555-DC-blinker.mrlab)#(examples/555-DC-blinker.mrlab)#g' "$destination/README.md"
cp docs/555-CD4026-counter.mrlab "$destination/examples/"
sed -i 's#(555-CD4026-counter.mrlab)#(../examples/555-CD4026-counter.mrlab)#g' "$destination/guides/displays.md" "$destination/guides/build.md"
sed -i 's#(guides/555-CD4026-counter.mrlab)#(examples/555-CD4026-counter.mrlab)#g' "$destination/README.md"
git rev-parse HEAD > "$destination/REVISION.txt"

for tool in Cli Mcp; do
  dotnet publish "src/$tool" --configuration Release --runtime win-x64 --self-contained true -o "$destination/tools/${tool,,}"
done
