#!/bin/sh
# Build + package VirtualPad for the RimWorld Android port (port17, game 1.7.5005).
# Requires: mono (apt), tools/mcs.exe, tools/net10ref, tools/rimref5005, tools/port17/0Harmony.dll
set -e
W=/root/workspace
R=$W/tools/net10ref/ref/net10.0
G=$W/tools/rimref5005/ref/net10.0
SRC=$W/VirtualPad/Source
OUT=$SRC/bin/VirtualPad.dll
VER=1.0.0

mkdir -p "$SRC/bin"
mono "$W/tools/mcs.exe" -nostdlib -target:library -langversion:7 -out:"$OUT" \
  -r:$R/System.Runtime.dll -r:$R/netstandard.dll -r:$R/System.Reflection.dll \
  -r:$R/System.Collections.dll -r:$R/System.Runtime.InteropServices.dll \
  -r:$R/System.Runtime.Extensions.dll \
  -r:$G/Assembly-CSharp.dll -r:$G/UnityStubs.dll \
  -r:$W/tools/port17/0Harmony.dll \
  "$SRC/Bootstrap.cs" "$SRC/Pad.cs" "$SRC/PadControl.cs" "$SRC/Keymap.cs" "$SRC/Presets.cs" "$SRC/WorldCameraPan.cs" \
  "$SRC/InputRouter.cs" "$SRC/Inject.cs" "$SRC/Overlay.cs" \
  "$SRC/CameraPan.cs" "$SRC/PortMode.cs" "$SRC/VirtualPadSettings.cs" "$SRC/SettingsWindow.cs"

rm -rf "$W/VirtualPad/dist"
mkdir -p "$W/VirtualPad/dist/VirtualPad/About" "$W/VirtualPad/dist/VirtualPad/Assemblies"
cp "$W/VirtualPad/About/About.xml" "$W/VirtualPad/dist/VirtualPad/About/"
cp "$OUT" "$W/VirtualPad/dist/VirtualPad/Assemblies/"
cp "$W/VirtualPad/README.txt" "$W/VirtualPad/dist/VirtualPad/"
cp -r "$W/VirtualPad/Languages" "$W/VirtualPad/dist/VirtualPad/"
cd "$W/VirtualPad/dist"
python3 - "$VER" <<'EOF'
import sys, zipfile, os
ver=sys.argv[1]
out='VirtualPad_%s.zip'%ver
with zipfile.ZipFile(out,'w',zipfile.ZIP_DEFLATED) as z:
    for b,d,fs in os.walk('VirtualPad'):
        for f in fs:
            p=os.path.join(b,f); z.write(p,os.path.relpath(p,'.'))
print('zip', out, os.path.getsize(out))
EOF
cp "$W/VirtualPad/dist/VirtualPad_$VER.zip" /sdcard/Download/DSH-Go/
echo "built $VER"
