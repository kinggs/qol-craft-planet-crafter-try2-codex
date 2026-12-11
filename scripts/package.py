"""Package the plugin and its build identification, with paths relative to BepInEx/plugins."""
import sys
from pathlib import Path
from zipfile import ZIP_DEFLATED, ZipFile

label, stamp = sys.argv[1:]
dll = Path("src/bin/Release/netstandard2.1/QolCraft.dll")
target = Path("dist") / f"QoL-Craft-{label}-{stamp}.zip"
target.parent.mkdir(exist_ok=True)
member = "QoL-Craft/QolCraft.dll"
assert stamp.encode("ascii") in dll.read_bytes(), "release DLL lacks the requested build stamp"
version_member = "QoL-Craft/version.txt"
version_text = f"Run: {label}\nDisplayVersion: {stamp}\n"
with ZipFile(target, "w", ZIP_DEFLATED) as archive:
    archive.write(dll, member)
    archive.writestr(version_member, version_text)
with ZipFile(target) as archive:
    assert archive.namelist() == [member, version_member]
    assert archive.read(member) == dll.read_bytes()
    assert archive.read(version_member).decode("utf-8") == version_text
    assert all(entry.create_system == 3 for entry in archive.infolist())
print(target)
