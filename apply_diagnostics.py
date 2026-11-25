"""Safely add two timing hooks to an existing RomanceIQOnline.cs.
Run from the root of your Unity project: python apply_diagnostics.py
Requires the earlier pre-generation patch to be installed already.
"""
from pathlib import Path
import re
import sys

src = Path('Assets/Scripts/RomanceIQ/RomanceIQOnline.cs')
if not src.is_file():
    sys.exit('ERROR: Run this from the Unity project root (RomanceIQOnline.cs was not found).')

old = src.read_bytes()
newline = b'\r\n' if b'\r\n' in old else b'\n'
if b'VNDiagnosticForegroundStart();' in old and b'VNDiagnosticForegroundDone();' in old:
    print('Already applied. No changes made.')
    sys.exit(0)
if b'VNDiagnosticForegroundStart();' in old or b'VNDiagnosticForegroundDone();' in old:
    sys.exit('ERROR: One timing hook already exists; inspect the file before applying again.')

p1 = re.compile(rb'(IEnumerator[ \t]+VNLoadOnlineStory\(\)[ \t]*\r?\n[ \t]*\{[ \t]*\r?\n)')
p2 = re.compile(rb'(ShowVNNode\(\);[ \t]*\r?\n)([ \t]*)(VNStartPrefetch\(nodeId, path, received\.choices\);)')
if len(p1.findall(old)) != 1 or len(p2.findall(old)) != 1:
    sys.exit('ERROR: Could not uniquely locate both insertion points. No changes made; use the README manual instructions.')

new = p1.sub(lambda m: m.group(1) + b'            VNDiagnosticForegroundStart();' + newline, old, count=1)
new = p2.sub(lambda m: m.group(1) + m.group(2) + b'VNDiagnosticForegroundDone();' + newline + m.group(2) + m.group(3), new, count=1)

backup = src.with_suffix(src.suffix + '.before-diagnostics.bak')
if backup.exists():
    sys.exit(f'ERROR: Existing backup at {backup}. No changes made to avoid overwriting it.')
backup.write_bytes(old)
src.write_bytes(new)
print(f'Updated {src}\nSaved backup as {backup}\nBuild Unity WebGL and examine [RomanceIQ Perf] in the browser console.')
