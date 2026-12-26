"""Check the exported resources on the Linux packaging host, before upload."""
from pathlib import Path
import struct
import sys

package = Path(sys.argv[1])
icon = Path("src/GodotClient/mr.ico").read_bytes()
pack = (package / "MRLab.pck").read_bytes()
if not all(item in pack for item in (b"application/config/windows_native_icon", b"res://mr.ico", icon)):
    raise SystemExit("Missing native taskbar icon or setting in MRLab.pck")

# Godot 4.8 copies these six ICO frames verbatim to the executable's icon resources.
exe = (package / "MRLab.exe").read_bytes()
required = {16, 32, 48, 64, 128, 256}
count = struct.unpack_from("<H", icon, 4)[0]
for index in range(count):
    width, height, size, offset = struct.unpack_from("<BB6xII", icon, 6 + 16 * index)
    if width == height and size and offset + size <= len(icon) and icon[offset:offset + size] in exe:
        required.discard(width or 256)
if required:
    raise SystemExit(f"Missing MRLab.exe icon sizes: {sorted(required)}")
print("WINDOWS_ICONS_OK")
