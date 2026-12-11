"""Package exactly the plugin, with paths relative to BepInEx/plugins."""
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

label, stamp = sys.argv[1:]
dll = Path("src/bin/Release/netstandard2.1/QolCraft.dll")
target = Path("dist") / f"QoL-Craft-{label}-{stamp}.zip"
target.parent.mkdir(exist_ok=True)
member = "QoL-Craft/QolCraft.dll"
assert stamp.encode("ascii") in dll.read_bytes(), "release DLL lacks the requested build stamp"
with ZipFile(target, "w", ZIP_DEFLATED) as archive:
    archive.write(dll, member)
with ZipFile(target) as archive:
    assert archive.namelist() == [member]
    assert archive.read(member) == dll.read_bytes()
    assert archive.getinfo(member).create_system == 3
print(target)
